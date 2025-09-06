using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace ProcastiNope.Utils;

internal class ImageUtils
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    public static Bitmap TakeScreenshot()
    {
        var rawBitmap = CaptureScreen();
        var croppedBitmap = CropToContent(rawBitmap);
        rawBitmap.Dispose();
        return croppedBitmap;
    }

    private static Bitmap CaptureScreen()
    {
        // Try to get the foreground window first
        IntPtr foregroundWindow = GetForegroundWindow();
        
        // Check if the foreground window is maximized/fullscreen
        if (foregroundWindow != IntPtr.Zero && IsZoomed(foregroundWindow))
        {
            // Get window title to see if it's a game or application
            var title = new StringBuilder(256);
            GetWindowText(foregroundWindow, title, title.Capacity);
            var windowTitle = title.ToString();
            
            // If we have a window title and it's maximized, capture just that window
            if (!string.IsNullOrEmpty(windowTitle))
            {
                if (GetWindowRect(foregroundWindow, out RECT windowRect))
                {
                    int width = windowRect.Right - windowRect.Left;
                    int height = windowRect.Bottom - windowRect.Top;
                    
                    if (width > 0 && height > 0)
                    {
                        var windowBmp = new Bitmap(width, height);
                        using (var g = Graphics.FromImage(windowBmp))
                        {
                            g.CopyFromScreen(windowRect.Left, windowRect.Top, 0, 0, new Size(width, height));
                        }
                        return windowBmp;
                    }
                }
            }
        }
        
        // Fallback to full virtual screen capture
        Rectangle virtualScreen = SystemInformation.VirtualScreen;
        var bmp = new Bitmap(virtualScreen.Width, virtualScreen.Height);
        using (var g = Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(
                sourceX: virtualScreen.Left,
                sourceY: virtualScreen.Top,
                destinationX: 0,
                destinationY: 0,
                blockRegionSize: virtualScreen.Size,
                copyPixelOperation: CopyPixelOperation.SourceCopy
            );
        }
        return bmp;
    }

    private static Bitmap CropToContent(Bitmap original)
    {
        try
        {
            // Find the bounds of non-empty content
            int minX = original.Width;
            int minY = original.Height;
            int maxX = 0;
            int maxY = 0;
            bool hasContent = false;

            // Sample pixels to find content bounds (check every 4th pixel for performance)
            for (int y = 0; y < original.Height; y += 4)
            {
                for (int x = 0; x < original.Width; x += 4)
                {
                    Color pixel = original.GetPixel(x, y);
                    
                    // Consider a pixel as "content" if it's not pure black or white
                    // and has some color variation
                    if (!IsBlankPixel(pixel))
                    {
                        hasContent = true;
                        minX = Math.Min(minX, x);
                        minY = Math.Min(minY, y);
                        maxX = Math.Max(maxX, x);
                        maxY = Math.Max(maxY, y);
                    }
                }
            }

            // If no content found, return original
            if (!hasContent || minX >= maxX || minY >= maxY)
            {
                return new Bitmap(original);
            }

            // Add some padding around the content
            int padding = 20;
            minX = Math.Max(0, minX - padding);
            minY = Math.Max(0, minY - padding);
            maxX = Math.Min(original.Width - 1, maxX + padding);
            maxY = Math.Min(original.Height - 1, maxY + padding);

            int cropWidth = maxX - minX + 1;
            int cropHeight = maxY - minY + 1;

            // Create cropped bitmap
            var croppedBitmap = new Bitmap(cropWidth, cropHeight);
            using (var g = Graphics.FromImage(croppedBitmap))
            {
                g.DrawImage(original, 
                    new Rectangle(0, 0, cropWidth, cropHeight),
                    new Rectangle(minX, minY, cropWidth, cropHeight),
                    GraphicsUnit.Pixel);
            }

            return croppedBitmap;
        }
        catch
        {
            // If cropping fails, return a copy of the original
            return new Bitmap(original);
        }
    }

    private static bool IsBlankPixel(Color pixel)
    {
        // Consider pixel blank if it's very close to black or white
        int threshold = 15;
        bool isNearBlack = pixel.R < threshold && pixel.G < threshold && pixel.B < threshold;
        bool isNearWhite = pixel.R > (255 - threshold) && pixel.G > (255 - threshold) && pixel.B > (255 - threshold);
        
        return isNearBlack || isNearWhite;
    }

    public static string ConvertToBase64Jpg(Bitmap bmp, long quality)
    {
        var jpgEncoder = GetEncoder(ImageFormat.Jpeg);

        using var ms = new MemoryStream();
        using var encParams = new EncoderParameters(1);
        encParams.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);

        bmp.Save(ms, jpgEncoder, encParams);
        byte[] imageBytes = ms.ToArray();

        return "data:image/jpeg;base64,"+Convert.ToBase64String(imageBytes);
    }

    static ImageCodecInfo GetEncoder(ImageFormat format)
    {
        ImageCodecInfo[] codecs = ImageCodecInfo.GetImageDecoders();
        foreach (var codec in codecs)
        {
            if (codec.FormatID == format.Guid)
                return codec;
        }
        throw new InvalidOperationException("JPEG encoder not found");
    }
}
