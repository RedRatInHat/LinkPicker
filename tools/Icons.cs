using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Build every size directly from the same transparent LinkPicker master.
internal static class Icons
{
    internal static void Save(BitmapSource bitmap, Stream output)
    {
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        png.Save(output);
    }
    internal static BitmapSource Render(BitmapSource source, int size)
    {
        double scale = (double)size / source.PixelWidth;
        return new TransformedBitmap(source, new ScaleTransform(scale, scale));
    }
    internal static BitmapSource LoadMark(string path)
    {
        BitmapSource frame;
        using (var input = File.OpenRead(path))
            frame = new PngBitmapDecoder(input, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
        // The master has 1/255 alpha specks in the holes. Snap only the two
        // endpoints before premultiplying, keeping antialiased edges intact.
        int stride = frame.PixelWidth * 4;
        byte[] pixels = new byte[stride * frame.PixelHeight];
        new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, stride, 0);
        for (int i = 3; i < pixels.Length; i += 4)
        {
            if (pixels[i] == 1) pixels[i] = 0;
            if (pixels[i] == 254) pixels[i] = 255;
        }
        // Visible bounds: (29, 21) to (1174, 1224). Pad the full master
        // to center the artwork with 56 px of clearance above and below.
        var mark = new WriteableBitmap(1316, 1316, 96, 96, PixelFormats.Bgra32, null);
        mark.WritePixels(new Int32Rect(56, 35, frame.PixelWidth, frame.PixelHeight), pixels, stride, 0);
        return new FormatConvertedBitmap(mark, PixelFormats.Pbgra32, null, 0);
    }
    [STAThread] public static void Main(string[] args)
    {
        var source = LoadMark(args[1]);
        Directory.CreateDirectory(args[0]);
        int[] sizes = { 16,20,24,32,40,48,64,96,128,256 };
        using (var output = new BinaryWriter(File.Create(Path.Combine(args[0],"LinkPicker.ico"))))
        using (var images = new MemoryStream())
        {
            output.Write((short)0); output.Write((short)1); output.Write((short)sizes.Length);
            foreach (int side in sizes)
            {
                int offset = (int)images.Length;
                Save(Render(source, side),images);
                output.Write((byte)side); output.Write((byte)side); output.Write((short)0);
                output.Write((short)1); output.Write((short)32);
                output.Write((int)images.Length - offset); output.Write(6+16*sizes.Length+offset);
            }
            output.Write(images.ToArray());
        }
        foreach (int side in new[]{44,50,150,300,512})
            using (var output = File.Create(Path.Combine(args[0],"icon-" + side + ".png"))) Save(Render(source, side),output);
    }
}
