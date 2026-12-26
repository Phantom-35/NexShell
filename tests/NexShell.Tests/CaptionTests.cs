using NexShell.Core;

internal static class CaptionTests
{
    internal static void Run()
    {
        int[] normal = [20, 20, 20, 9, 9, 9, 2, 8, 8, 8, 2, 2, 2];
        Check(CaptionModel.StripWidth(normal, 4) == 40, "A thin gap between two buttons belongs to the strip");
        Check(CaptionModel.StripWidth([11, .. normal], 4) == 44, "The resize edge comes first");
        Check(CaptionModel.StripWidth([1, 1, 1, 1, 1, 1], 4) == 0, "A self-drawn window without an answer keeps its buttons");
        Check(CaptionModel.StripWidth([20, 20, 20, 2, 2], 4) == 0, "A dialog with only a close button stays as it is");
        Check(CaptionModel.StripWidth([1, 1, 1, 1, 1, 1, 20, 9, 8], 4) == 0, "Buttons away from the edge are not covered");

        Check(CaptionModel.Classify(138, 31, 1) == CaptionKind.Bar && CaptionModel.Classify(138, 23, 1) == CaptionKind.Bar, "Normal and maximized title bar");
        Check(CaptionModel.Classify(138, 0, 1) == CaptionKind.Corner && CaptionModel.Classify(276, 62, 2) == CaptionKind.Bar, "Tabs in the title bar and high DPI");
        Check(CaptionModel.Classify(0, 31, 1) == CaptionKind.None, "Unknown strip");

        Check(CaptionModel.StripHeight([12, 20, 20, 20, 20, 20, 20, 20, 1], 4) == (0, 32), "The strip Windows draws, below the resize edge");
        Check(CaptionModel.StripHeight([12, 12, .. Enumerable.Repeat(20, 14), 1, 1], 4) == (0, 64), "A higher strip as in Spotify");
        Check(CaptionModel.StripHeight([2, 2, 2, 2, 2, 20, 20, 20, 1], 4) == (20, 12), "Buttons below a free edge");
        Check(CaptionModel.StripHeight([1, 1, 1], 4) == (0, 0), "No close button in this column");

        var display = new PixelRect(-1920, 0, 1920, 1080);
        Check(CaptionModel.FillDisplay(new(93, 100, 614, 407), new(100, 100, 600, 400), display) == new PixelRect(-1928, 0, 1936, 1088),
            "The content ends exactly at a display with negative coordinates");

        var work = new PixelRect(0, 0, 1921, 991);
        var left = CaptionModel.Arrange(work, WindowSpot.Left);
        var right = CaptionModel.Arrange(work, WindowSpot.Right);
        Check(left.Width + right.Width == 1921 && right.X == left.Width && left.Height == 991, "Halves leave no gap on odd sizes");
        var corner = CaptionModel.Arrange(work, WindowSpot.BottomRight);
        Check(corner.X + corner.Width == 1921 && corner.Y + corner.Height == 991, "Quarters reach the edge");

        Check(CaptionModel.AtEdge(display, (-900, 1079), true, false) && !CaptionModel.AtEdge(display, (-900, 1070), true, false), "Dock answers at the edge only");
        Check(CaptionModel.AtEdge(display, (-900, 1000), true, true), "A shown Dock stays below the pointer");
        Check(CaptionModel.AtEdge(display, (-960, 0), false, false) && !CaptionModel.AtEdge(display, (-1900, 0), false, false), "The Island leaves the buttons alone");
        Check(!CaptionModel.AtEdge(display, (500, 1079), true, false), "Another display");

        var settings = (new AppSettings { WindowButtonsExcluded = ["game", "GAME", "", "a\\b", null!] }).Normalize();
        Check(settings.WindowButtonsExcluded.SequenceEqual(["game"]) && !settings.WindowButtons, "Exclusions normalize and the buttons start off");
    }

    private static void Check(bool success, string scenario) { if (!success) throw new InvalidOperationException(scenario); }
}
