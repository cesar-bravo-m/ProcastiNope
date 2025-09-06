using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Drawing.Imaging;

namespace ProcastiNope.Utils;

internal class ImageUtils
{
    public static Bitmap TakeScreenshot()
    {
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
