using Microsoft.AspNetCore.Mvc;
using System.Text;
using SkiaSharp;
using YBlog.Models.Enums;

namespace YBlog.Areas.Common
{
    [Area("Common")]
    public class CaptchaController : Controller
    {
        public IActionResult Index()
        {
            var rand = new Random();
            int len = 6; //rand.Next(4, 6);
            char[] chars = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ".ToCharArray();
            var myStr = new StringBuilder();
            for (int iCount = 0; iCount < len; iCount++)
            {
                myStr.Append(chars[rand.Next(chars.Length)]);
            }
            var captcha = myStr.ToString();
            Request.HttpContext.Session.SetString(EnumSessionNames.Captcha.ToString(), captcha);
            using (var bitmap = new SKBitmap(120, 40))
            using (var canvas = new SKCanvas(bitmap))
            using (var typeface = SKTypeface.FromFamilyName("Arial") ?? SKTypeface.Default)
            using (var font = new SKFont(typeface, 26))
            using (var paint = new SKPaint { Color = SKColors.Black, IsAntialias = true })
            {
                canvas.Clear(SKColors.White);
                canvas.DrawText(captcha, 14, 29, SKTextAlign.Left, font, paint);
                canvas.Flush();
                using (var image = SKImage.FromBitmap(bitmap))
                using (var data = image.Encode(SKEncodedImageFormat.Jpeg, 80))
                {
                    return File(data.ToArray(), "image/jpeg");
                }
            }
        }
    }
}
