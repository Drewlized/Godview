using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading.Tasks;

namespace DrewOrbit;

internal static class PrintedDurationChecks
{
    internal static async Task Run(Action<bool,string> check, Action<string> log)
    {
        int seconds = Desktop.RequestedLength("Play the 3:15 video");
        check(seconds == 195, "Printed duration fixture reaches the duration route");
        if (Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages() == null)
        {
            log("SKIP Printed duration OCR: no Windows OCR language installed");
            return;
        }
        async Task<int> Match(string left, string right)
        {
            using var image = new Bitmap(680, 190);
            using (var g = Graphics.FromImage(image))
            using (var font = new Font("Arial", 32, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                g.Clear(Color.White);
                g.DrawString(left.Replace("|", "\n"), font, Brushes.Black, left.Contains("|")?40:225, left.Contains("|")?35:120);
                g.DrawString(right.Replace("|", "\n"), font, Brushes.Black, right.Contains("|")?380:565, right.Contains("|")?35:120);
            }
            using var data = new MemoryStream();
            image.Save(data, ImageFormat.Png);
            return await Desktop.PrintedDuration(Convert.ToBase64String(data.ToArray()),
                new Rectangle(-680, 30, 680, 190),
                [new(-680, 30, 340, 190), new(-340, 30, 340, 190)], seconds, default);
        }
        check(await Match("3:15", "7:42") == 0, "Printed duration on first card");
        check(await Match("7:42", "3:15") == 1, "Printed duration moved to second card");
        check(await Match("3:15", "3:15") == -2, "Duplicate printed durations ambiguous");
        check(await Match("5:20", "7:42") == -1, "Missing printed duration");
        var competing=await Match("3:15", "3:15|7:42");
        log($"Conflicting timestamps, competing card: {competing}");
        check(competing == -2, "Conflicting timestamps on competing card must abstain");
        var conflicting=await Match("3:15|7:42", "5:20");
        log($"Conflicting timestamps, single card: {conflicting}");
        check(conflicting == -2, "Requested duration among conflicting timestamps must abstain");
    }
}
