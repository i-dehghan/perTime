using SkiaSharp;

namespace PerTime.Api;

/// <summary>Open only bounded JPEG/PNG rasters, fully decode and re-encode a fresh
/// JPEG. Never store client filenames, metadata, trailing bytes or original content.</summary>
internal static class BusinessPhotoNormalizer
{
    public const int MaxInputBytes=4*1024*1024;
    public const int MaxOutputBytes=1024*1024;
    private static readonly byte[] PngSignature=[137,80,78,71,13,10,26,10];
    public static bool Supports(string? contentType)=>contentType is "image/jpeg" or "image/png";

    public static byte[]? Normalize(byte[] bytes,string contentType)
    {
        if(bytes.Length is <8 or >MaxInputBytes)return null;
        if(contentType=="image/jpeg" && !bytes.AsSpan().StartsWith(new byte[]{255,216,255})||
           contentType=="image/png" && !bytes.AsSpan().StartsWith(PngSignature)||!Supports(contentType))return null;
        using var data=SKData.CreateCopy(bytes);
        using var codec=SKCodec.Create(data);
        if(codec is null||codec.EncodedFormat!=(contentType=="image/png"?SKEncodedImageFormat.Png:SKEncodedImageFormat.Jpeg))return null;
        var width=codec.Info.Width;var height=codec.Info.Height;
        if(width is <1 or >4096||height is <1 or >4096||(long)width*height>12_000_000||codec.FrameCount>1)return null;
        using var color=SKColorSpace.CreateSrgb();
        var info=new SKImageInfo(width,height,SKColorType.Rgba8888,SKAlphaType.Premul,color);
        using var bitmap=new SKBitmap(info);
        if(codec.GetPixels(info,bitmap.GetPixels())!=SKCodecResult.Success)return null;
        var origin=codec.EncodedOrigin;
        var swap=origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var displayWidth=swap?height:width;var displayHeight=swap?width:height;
        var scale=Math.Min(1d,1024d/Math.Max(displayWidth,displayHeight));
        var target=new SKImageInfo(Math.Max(1,(int)Math.Round(displayWidth*scale)),Math.Max(1,(int)Math.Round(displayHeight*scale)),SKColorType.Rgba8888,SKAlphaType.Opaque,color);
        using var surface=SKSurface.Create(target);
        var canvas=surface.Canvas;
        canvas.Clear(SKColors.White);
        canvas.Scale((float)target.Width/displayWidth,(float)target.Height/displayHeight);
        switch(origin)
        {
            case SKEncodedOrigin.TopRight: canvas.Translate(width,0);canvas.Scale(-1,1);break;
            case SKEncodedOrigin.BottomRight: canvas.Translate(width,height);canvas.RotateDegrees(180);break;
            case SKEncodedOrigin.BottomLeft: canvas.Translate(0,height);canvas.Scale(1,-1);break;
            case SKEncodedOrigin.LeftTop: canvas.RotateDegrees(90);canvas.Scale(1,-1);break;
            case SKEncodedOrigin.RightTop: canvas.Translate(height,0);canvas.RotateDegrees(90);break;
            case SKEncodedOrigin.RightBottom: canvas.Translate(height,width);canvas.RotateDegrees(90);canvas.Scale(-1,1);break;
            case SKEncodedOrigin.LeftBottom: canvas.Translate(0,width);canvas.RotateDegrees(-90);break;
        }
        using var image=SKImage.FromBitmap(bitmap);
        canvas.DrawImage(image,0,0,new SKSamplingOptions(SKFilterMode.Linear));
        using var result=surface.Snapshot();
        using var jpeg=result.Encode(SKEncodedImageFormat.Jpeg,85);
        return jpeg is not null&&jpeg.Size<=MaxOutputBytes?jpeg.ToArray():null;
    }
}
