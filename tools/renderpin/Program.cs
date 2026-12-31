// one-shot tool: renders MDL2 pushpin glyphs to white PNGs for embedding
// usage: dotnet run --project tools/renderpin -- <segmdl2.ttf> <outDir>
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System;

var pfc = new PrivateFontCollection();
pfc.AddFontFile(args[0]);
var fam = pfc.Families[0];

// candidate pin glyphs from the Segoe MDL2 Assets set
var glyphs = new (string name, int cp)[]
{
    ("pin-e718", 0xE718),   // Pinned (vertical pin, filled)
    ("pin-e719", 0xE719),   // PinnedToast? render to compare
    ("pin-e77a", 0xE77A),   // PinnedFill
};

foreach (var (name, cp) in glyphs)
{
    int size = 96;
    using var bmp = new Bitmap(size, size);
    using var g = Graphics.FromImage(bmp);
    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
    using var f = new Font(fam, size * 0.70f, FontStyle.Regular, GraphicsUnit.Pixel);
    using var b = new SolidBrush(Color.White);
    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
    g.DrawString(char.ConvertFromUtf32(cp), f, b, new RectangleF(0, 0, size, size), sf);
    bmp.Save(Path.Combine(args[1], name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
    Console.WriteLine("rendered " + name);
}
