using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// The LinkPicker glyph is built from two open chain links and a pointer.
// The same vector produces the application icon and all package sizes.
internal static class Icons
{
    internal static SolidColorBrush ColorOf(string hex)
    {
        var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
        b.Freeze();
        return b;
    }
    internal static void Save(BitmapSource bitmap, Stream output)
    {
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        png.Save(output);
    }
    internal static BitmapSource Render(int size)
    {
        var visual = new DrawingVisual();
        var red = ColorOf(Palette.Red);
        var white = ColorOf("#F7F3ED");
        using (var g = visual.RenderOpen())
        {
            double scale = size / 128.0;
            g.PushTransform(new ScaleTransform(scale,scale));
            g.DrawRoundedRectangle(ColorOf("#101318"), null, new Rect(1,1,126,126),28,28);
            var pen = new Pen(white,12) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            g.DrawGeometry(null, pen, Geometry.Parse("M 58,41 L 71,28 A 20,20 0 0 1 99,56 L 89,66"));
            g.DrawGeometry(null, pen, Geometry.Parse("M 42,58 L 28,72 A 20,20 0 0 0 56,100 L 67,89"));
            g.DrawLine(pen,new Point(49,79),new Point(79,49));
            g.DrawGeometry(red, null, Geometry.Parse("M 66,65 L 113,83 L 95,89 L 108,104 L 99,112 L 85,96 L 78,114 Z"));
            g.Pop();
        }
        var target = new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);
        target.Render(visual);
        return target;
    }
    [STAThread] public static void Main(string[] args)
    {
        Directory.CreateDirectory(args[0]);
        int[] sizes = { 16,20,24,32,40,48,64,96,128,256 };
        using (var output = new BinaryWriter(File.Create(Path.Combine(args[0],"LinkPicker.ico"))))
        using (var images = new MemoryStream())
        {
            output.Write((short)0); output.Write((short)1); output.Write((short)sizes.Length);
            foreach (int side in sizes)
            {
                int offset = (int)images.Length;
                Save(Render(side),images);
                output.Write((byte)side); output.Write((byte)side); output.Write((short)0);
                output.Write((short)1); output.Write((short)32);
                output.Write((int)images.Length - offset); output.Write(6+16*sizes.Length+offset);
            }
            output.Write(images.ToArray());
        }
        foreach (int side in new[]{44,50,150,300,512})
            using (var output = File.Create(Path.Combine(args[0],"icon-" + side + ".png"))) Save(Render(side),output);
    }
}
