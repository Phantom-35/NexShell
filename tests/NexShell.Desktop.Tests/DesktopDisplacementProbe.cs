using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;

internal static partial class DesktopPreviewProbe
{
    public static int RunDisplacement(Application app) => Run(app, async () =>
    {
        if (!RenderCapability.IsPixelShaderVersionSupported(3, 0) || RenderCapability.Tier >> 16 < 2)
            throw new InvalidOperationException("Hardware WPF Shader Model 3 is unavailable.");
        var image = new Border
        {
            Background = new LinearGradientBrush(
                [new(Colors.Black, 0), new(Colors.Black, .5), new(Colors.White, .5), new(Colors.White, 1)],
                new Point(0, .5), new Point(1, .5))
        };
        var window = new Window
        {
            Title = "NexShell QA displacement", Content = image, Width = 400, Height = 220,
            Left = 120, Top = 160, Topmost = true, WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false
        };
        try
        {
            window.Show();
            await Task.Delay(350);
            uint beforeEdge = Sample(.1);
            uint beforeCenter = Sample(.5);
            image.Effect = new TextureDisplacement();
            await Task.Delay(350);
            uint afterEdge = Sample(.1);
            uint afterCenter = Sample(.5);
            if (beforeEdge != 0xffffff || beforeCenter != 0xffffff || afterEdge != 0 || afterCenter != 0xffffff)
                throw new InvalidOperationException($"Unexpected shader pixels: {beforeEdge:x6}/{beforeCenter:x6} -> {afterEdge:x6}/{afterCenter:x6}.");
            Console.WriteLine("PASS hardware Shader Model 3 displaces the edge of an owned WPF texture; center is unchanged.");
        }
        finally { window.Close(); }

        uint Sample(double y)
        {
            var point = image.PointToScreen(new Point(image.ActualWidth * .53, image.ActualHeight * y));
            NativePoint screen = new((int)point.X, (int)point.Y);
            if (WindowFromPoint(screen) != new WindowInteropHelper(window).Handle)
                throw new InvalidOperationException("Neutral displacement fixture is covered.");
            var dc = GetDC(0);
            try { return GetPixel(dc, screen.X, screen.Y); }
            finally { ReleaseDC(0, dc); }
        }
    });

    private sealed class TextureDisplacement : ShaderEffect
    {
        public static readonly DependencyProperty InputProperty = RegisterPixelShaderSamplerProperty(
            "Input", typeof(TextureDisplacement), 0);

        public TextureDisplacement()
        {
            PixelShader = Compile();
            UpdateShaderValue(InputProperty);
        }

        private static PixelShader Compile()
        {
            byte[] source = Encoding.ASCII.GetBytes("""
                sampler2D Source : register(s0);
                float4 main(float2 uv : TEXCOORD) : COLOR
                {
                    float edge = saturate((abs(uv.y - 0.5) - 0.15) / 0.35);
                    return tex2D(Source, float2(saturate(uv.x - 0.11 * edge * edge), uv.y));
                }
                """);
            int result = D3DCompile(source, (nuint)source.Length, 0, 0, 0, "main", "ps_3_0", 0, 0, out nint code, out nint errors);
            try
            {
                Marshal.ThrowExceptionForHR(result);
                var table = Marshal.ReadIntPtr(code);
                var pointer = Marshal.GetDelegateForFunctionPointer<GetBufferPointer>(Marshal.ReadIntPtr(table, IntPtr.Size * 3))(code);
                var size = Marshal.GetDelegateForFunctionPointer<GetBufferSize>(Marshal.ReadIntPtr(table, IntPtr.Size * 4))(code);
                byte[] bytecode = new byte[checked((int)size)];
                Marshal.Copy(pointer, bytecode, 0, bytecode.Length);
                using var buffer = new MemoryStream(bytecode);
                var shader = new PixelShader { ShaderRenderMode = ShaderRenderMode.HardwareOnly };
                shader.SetStreamSource(buffer);
                return shader;
            }
            finally
            {
                if (errors != 0) Marshal.Release(errors);
                if (code != 0) Marshal.Release(code);
            }
        }

        private delegate nint GetBufferPointer(nint self);
        private delegate nuint GetBufferSize(nint self);

        [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)]
        private static extern int D3DCompile(byte[] source, nuint length, nint name, nint macros, nint include,
            string entry, string target, uint flags, uint effectFlags, out nint code, out nint errors);
    }
}
