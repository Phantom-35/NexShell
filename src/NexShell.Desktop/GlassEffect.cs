using System.Runtime.InteropServices;
using NexShell.Core;
using Windows.Graphics.Effects;
using Windows.UI.Composition;
using WinRT;

namespace NexShell.Desktop;

// Direct2D effect descriptions for the Windows compositor. The compositor runs
// them on the live backdrop; no pixel ever reaches NexShell.
internal sealed class GlassEffect : IGraphicsEffect, IGraphicsEffectSource, IGraphicsEffectD2D1Interop
{
    private static readonly Guid ColorMatrix = new("921F03D6-641C-47DF-852D-B4BB6153AE11");
    private static readonly Guid GaussianBlur = new("1FEB6D69-2FE6-4AC9-8C58-1D7F93E7A6A5");
    private const string Backdrop = "backdrop";

    private GlassEffect(Guid id, object[] properties, IGraphicsEffectSource source)
    {
        Id = id;
        Properties = properties;
        Source = source;
    }

    public string Name { get; set; } = "";
    public Guid Id { get; }
    public object[] Properties { get; }
    public IGraphicsEffectSource Source { get; }

    // Vivid colors with a bounded luminance: text keeps its contrast on any
    // background without a nearly opaque tint above the blur.
    public static CompositionEffectBrush Create(Compositor compositor, CompositionBrush backdrop, bool light, float glow, float saturation,
        (double Gain, double Lift)? range = null, float blur = 0)
    {
        var (gain, lift) = range ?? AdaptiveGlass.Luminance(light);
        IGraphicsEffectSource scene = new CompositionEffectSourceParameter(Backdrop);
        // Windows blurs the scene by a fixed amount. A second pass turns hard blocks of colour into a calm transition.
        // Balanced quality, hard border: the edge repeats instead of fading out.
        if (blur > 0) scene = new GlassEffect(GaussianBlur, [blur, 1u, 1u], scene);
        var effect = new GlassEffect(ColorMatrix, [Matrix((float)gain, (float)lift + glow, saturation), 1u, true], scene);
        using var factory = compositor.CreateEffectFactory(effect);
        var brush = factory.CreateBrush();
        brush.SetSourceParameter(Backdrop, backdrop);
        return brush;
    }

    // Building an effect takes long enough to be seen while a panel opens. Every ring is built once per run and used by all shapes.
    [ThreadStatic] private static Dictionary<(float, float, bool), CompositionEffectFactory>? _rings;
    private const string Blur = "Blur", Amount = "BlurAmount";

    /// <summary>One ring of the liquid glass. Its blur can change at any time through <see cref="Soften"/>.</summary>
    public static CompositionEffectBrush Ring(Compositor compositor, CompositionBrush scene, float glow, float saturation, bool soft)
    {
        _rings ??= [];
        if (!_rings.TryGetValue((glow, saturation, soft), out var factory))
        {
            IGraphicsEffectSource source = new CompositionEffectSourceParameter(Backdrop);
            if (soft) source = new GlassEffect(GaussianBlur, [1f, 1u, 1u], source) { Name = Blur };
            var effect = new GlassEffect(ColorMatrix, [Matrix(1, glow, saturation), 1u, true], source);
            _rings[(glow, saturation, soft)] = factory = soft ? compositor.CreateEffectFactory(effect, [Blur + "." + Amount]) : compositor.CreateEffectFactory(effect);
        }
        var brush = factory.CreateBrush();
        brush.SetSourceParameter(Backdrop, scene);
        return brush;
    }

    public static void Soften(CompositionEffectBrush ring, float blur) => ring.Properties.InsertScalar(Blur + "." + Amount, blur);

    private static float[] Matrix(float gain, float lift, float saturation)
    {
        const float red = .2126f, green = .7152f, blue = .0722f;
        float rest = 1 - saturation;
        float r = rest * red * gain, g = rest * green * gain, b = rest * blue * gain, own = saturation * gain;
        return
        [
            r + own, r, r, 0,
            g, g + own, g, 0,
            b, b, b + own, 0,
            0, 0, 0, 1,
            lift, lift, lift, 0
        ];
    }
}

[WindowsRuntimeType, WindowsRuntimeHelperType(typeof(GraphicsEffectInterop)), Guid("2FC57384-A068-44D7-A331-30982FCF7177")]
internal interface IGraphicsEffectD2D1Interop
{
    Guid Id { get; }
    object[] Properties { get; }
    IGraphicsEffectSource Source { get; }
}

[Guid("2FC57384-A068-44D7-A331-30982FCF7177")]
internal static class GraphicsEffectInterop
{
    private const int NotImplemented = unchecked((int)0x80004001);
    private static readonly Guid PropertyValue = new("4BD682DD-7554-40E9-9A9B-82654EDE7E62");

    private delegate int GetId(nint self, out Guid id);
    private delegate int GetMapping(nint self, nint name, nint index, nint mapping);
    private delegate int GetCount(nint self, out uint count);
    private delegate int GetItem(nint self, uint index, out nint item);

    // Rooted for the process lifetime because the compositor keeps the vtable.
    private static readonly Delegate[] Methods =
    [
        new GetId((nint self, out Guid id) => { id = Target(self).Id; return 0; }),
        new GetMapping((_, name, index, mapping) =>
        {
            // Only the strength of the blur changes later. It is the first property and is passed on as it is.
            if (Marshal.PtrToStringUni(name) != "BlurAmount") return NotImplemented;
            Marshal.WriteInt32(index, 0);
            Marshal.WriteInt32(mapping, 1);
            return 0;
        }),
        new GetCount((nint self, out uint count) => { count = (uint)Target(self).Properties.Length; return 0; }),
        new GetItem((nint self, uint index, out nint item) =>
        {
            item = 0;
            nint value = 0;
            try
            {
                value = MarshalInspectable<object>.FromManaged(Target(self).Properties[index]);
                return Marshal.QueryInterface(value, in PropertyValue, out item);
            }
            catch (Exception ex) { return Marshal.GetHRForException(ex); }
            finally { if (value != 0) _ = Marshal.Release(value); }
        }),
        new GetItem((nint self, uint _, out nint item) =>
        {
            item = 0;
            try { item = MarshalInterface<IGraphicsEffectSource>.FromManaged(Target(self).Source); return 0; }
            catch (Exception ex) { return Marshal.GetHRForException(ex); }
        }),
        new GetCount((nint _, out uint count) => { count = 1; return 0; })
    ];

    public static readonly nint AbiToProjectionVftablePtr = CreateTable();

    private static nint CreateTable()
    {
        nint table = Marshal.AllocHGlobal(nint.Size * (3 + Methods.Length));
        ComWrappers.GetIUnknownImpl(out nint query, out nint addRef, out nint release);
        nint[] entries = [query, addRef, release, .. Methods.Select(Marshal.GetFunctionPointerForDelegate)];
        Marshal.Copy(entries, 0, table, entries.Length);
        return table;
    }

    private static IGraphicsEffectD2D1Interop Target(nint self) => ComWrappersSupport.FindObject<IGraphicsEffectD2D1Interop>(self);
}
