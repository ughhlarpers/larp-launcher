using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO.Compression;

static class MenuArtwork {
    // Keep assignments stable across navigation and launcher restarts.
    static readonly string[] screens={
        "home","launch","tools","download a build","import & sources","stats","guided setup",
        "optional setup","kerosene","debug saves","import saves","storage","edit preset 1",
        "edit preset 2","edit preset 3","crash details","advanced settings","input bindings",
        "assign key","game settings","custom resolution","Radeon build settings",
        "game settings/picture","game settings/untested","game settings/controls","saves","installed","players","mouse"
    };

    internal static int Number(string screen){
        int i=Array.FindIndex(screens,s=>String.Equals(s,screen,StringComparison.OrdinalIgnoreCase));
        return i<0 ? 1 : i+1;
    }

    internal static Bitmap Load(int number){
        using(var stream=typeof(MenuArtwork).Assembly.GetManifestResourceStream("menu-art.zip"))
        using(var art=new ZipArchive(stream,ZipArchiveMode.Read)){
            var entry=art.GetEntry(number.ToString("00",System.Globalization.CultureInfo.InvariantCulture)+".jpg");
            using(var input=entry.Open())
            using(var image=new Bitmap(input))return new Bitmap(image);
        }
    }

    internal static Bitmap Render(Bitmap source,Size size){
        var result=new Bitmap(size.Width,size.Height);
        var bounds=new Rectangle(Point.Empty,size);
        using(var g=Graphics.FromImage(result)){
            double scale=Math.Max((double)size.Width/source.Width,(double)size.Height/source.Height);
            int w=(int)Math.Ceiling(scale*source.Width),h=(int)Math.Ceiling(scale*source.Height);
            g.DrawImage(source,(size.Width-w)/2,(size.Height-h)/2,w,h);
            using(var shade=new LinearGradientBrush(bounds,Color.FromArgb(153,0,0,0),Color.FromArgb(235,0,0,0),90f))
                g.FillRectangle(shade,bounds);
        }
        return result;
    }
}
