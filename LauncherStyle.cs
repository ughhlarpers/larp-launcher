using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;

static class ControlShape {
    internal static System.Drawing.Drawing2D.GraphicsPath Outline(Control control,int inset){
        var size=control.ClientSize;
        int w=Math.Max(1,size.Width-1-inset*2),h=Math.Max(1,size.Height-1-inset*2);
        int d=Math.Min(Math.Min(w,h),Math.Max(10,control.Font.Height));
        var path=new System.Drawing.Drawing2D.GraphicsPath();
        path.AddArc(inset,inset,d,d,180,90);
        path.AddArc(inset+w-d,inset,d,d,270,90);
        path.AddArc(inset+w-d,inset+h-d,d,d,0,90);
        path.AddArc(inset,inset+h-d,d,d,90,90);
        path.CloseFigure();
        return path;
    }
    internal static void PaintSurface(Graphics g,Control control,Color edge,bool hover,bool down){
        var state=g.Save();
        var surface=control.Parent;
        while(surface!=null && !(surface is GlassPanel) && surface.BackgroundImage==null && surface.BackColor.A==0)
            surface=surface.Parent;
        if(surface is GlassPanel){
            var origin=surface.PointToClient(control.PointToScreen(Point.Empty));
            var before=g.Save();g.TranslateTransform(-origin.X,-origin.Y);((GlassPanel)surface).PaintGlass(g);g.Restore(before);
        }else if(surface!=null && surface.BackgroundImage!=null){
            var origin=surface.PointToClient(control.PointToScreen(Point.Empty));
            g.DrawImage(surface.BackgroundImage,control.ClientRectangle,new Rectangle(origin,control.ClientSize),GraphicsUnit.Pixel);
        }else g.Clear(surface==null?LauncherStyle.Canvas:surface.BackColor);
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using(var shape=Outline(control,2)){
            bool primary=control.Name=="primaryLaunch" && control.Enabled;
            var fillColor=primary?(down?LauncherStyle.PrimaryPressed:hover?LauncherStyle.PrimaryHover:LauncherStyle.Primary):
                !control.Enabled?LauncherStyle.Surface:(down?LauncherStyle.Canvas:hover?LauncherStyle.Hover:LauncherStyle.Surface);
            if(primary && !SystemInformation.HighContrast)edge=LauncherStyle.Focus;
            if(SystemInformation.HighContrast){fillColor=SystemColors.Control;edge=SystemColors.WindowText;}
            using(var fill=new SolidBrush(fillColor))g.FillPath(fill,shape);
            using(var stroke=new Pen(edge,1f))g.DrawPath(stroke,shape);
        }
        g.Restore(state);
    }
}

class LauncherButton : Button {
    bool pressed;
    internal bool NavigationItem;
    const int CaptionInsetX=6,CaptionInsetY=2,ImageCaptionGap=4;
    public LauncherButton(){Cursor=Cursors.Hand;DoubleBuffered=true;}
    TextFormatFlags CaptionFlags{
        get{
            var flags=TextFormatFlags.SingleLine|TextFormatFlags.NoPadding;
            if(!UseMnemonic)flags|=TextFormatFlags.NoPrefix;
            else if(!ShowKeyboardCues)flags|=TextFormatFlags.HidePrefix;
            return flags;
        }
    }
    Size CaptionSize{
        get{return String.IsNullOrEmpty(Text)?Size.Empty:TextRenderer.MeasureText(Text,Font,Size.Empty,CaptionFlags);}
    }
    internal Size RequiredCaptionSize{
        get{
            var caption=CaptionSize;
            int gap=Image!=null&&caption.Width!=0?ImageCaptionGap:0;
            return new Size(caption.Width+(Image==null?0:Image.Width)+gap+(NavigationItem?0:CaptionInsetX*2),
                Math.Max(caption.Height,Image==null?0:Image.Height)+(NavigationItem?0:CaptionInsetY*2));
        }
    }
    public override Size GetPreferredSize(Size proposed){
        Size standard=base.GetPreferredSize(proposed), caption=RequiredCaptionSize;
        // Our owner-drawn bounds are smaller than the native Button sizing model.
        // Include those insets so even an unpadded AutoSize dialog button fits.
        return new Size(Math.Max(standard.Width,caption.Width+8),Math.Max(standard.Height,caption.Height+6));
    }
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);pressed=e.Button==MouseButtons.Left;Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e){pressed=false;base.OnMouseUp(e);Invalidate();}
    protected override void OnMouseCaptureChanged(EventArgs e){pressed=false;base.OnMouseCaptureChanged(e);Invalidate();}
    protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);if(e.KeyCode==Keys.Space){pressed=true;Invalidate();}}
    protected override void OnKeyUp(KeyEventArgs e){pressed=false;base.OnKeyUp(e);Invalidate();}
    protected void PaintButtonSurface(Graphics g){
        bool over=Enabled && ClientRectangle.Contains(PointToClient(Cursor.Position));
        Color edge=Color.FromArgb(85,154,154,154);
        if(Enabled && FlatAppearance.BorderColor==LauncherStyle.Accent)edge=Color.FromArgb(175,LauncherStyle.Accent);
        if(Focused && ShowFocusCues)edge=LauncherStyle.Focus;
        else if(over)edge=Color.FromArgb(165,LauncherStyle.Muted);
        ControlShape.PaintSurface(g,this,edge,over,pressed);
    }
    protected override void OnPaint(PaintEventArgs e){
        if(Width<5 || Height<5)return;
        if(NavigationItem){
            bool selected=FlatAppearance.BorderColor==LauncherStyle.Accent;
            e.Graphics.Clear(LauncherStyle.Surface);
            var navFlags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,selected?Color.White:LauncherStyle.Muted,navFlags);
            if(selected)using(var line=new Pen(LauncherStyle.Focus,2))e.Graphics.DrawLine(line,Width/2-9,Height-5,Width/2+9,Height-5);
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-2,-2),Color.White,Color.Black);
            return;
        }
        PaintButtonSurface(e.Graphics);
        var bounds=Rectangle.Inflate(ClientRectangle,-CaptionInsetX,-CaptionInsetY);
        if(Image!=null){
            int gap=String.IsNullOrEmpty(Text)?0:ImageCaptionGap;
            int textWidth=CaptionSize.Width;
            int x=bounds.Left+Math.Max(0,(bounds.Width-Image.Width-gap-textWidth)/2);
            e.Graphics.DrawImage(Image,x,(Height-Image.Height)/2,Image.Width,Image.Height);
            int start=x+Image.Width+gap;
            bounds=new Rectangle(start,bounds.Top,Math.Min(textWidth,Math.Max(0,bounds.Right-start)),bounds.Height);
        }
        var flags=CaptionFlags|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis;
        TextRenderer.DrawText(e.Graphics,Text,Font,bounds,SystemInformation.HighContrast?(Enabled?SystemColors.ControlText:SystemColors.GrayText):(Enabled?ForeColor:LauncherStyle.Muted),flags);
    }
}
sealed class LauncherDropdown : ComboBox {
    internal Func<object,string> DisplayLabel;
    public LauncherDropdown(){
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,true);
        DrawMode=DrawMode.OwnerDrawFixed;
        FlatStyle=FlatStyle.Flat;
        Cursor=Cursors.Hand;
        ItemHeight=Font.Height+8;
    }
    protected override void OnFontChanged(EventArgs e){base.OnFontChanged(e);ItemHeight=Font.Height+8;}

    string Label(object item){return item==null?"":DisplayLabel==null?GetItemText(item):DisplayLabel(item);}
    const TextFormatFlags LabelFormat=TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis;
    protected override void OnDrawItem(DrawItemEventArgs e){
        bool selected=(e.State & DrawItemState.Selected)!=0;
        using(var brush=new SolidBrush(selected?LauncherStyle.Hover:LauncherStyle.Field))e.Graphics.FillRectangle(brush,e.Bounds);
        if(selected)using(var brush=new SolidBrush(LauncherStyle.Accent))e.Graphics.FillRectangle(brush,e.Bounds.X+2,e.Bounds.Y+4,2,Math.Max(1,e.Bounds.Height-8));
        if(e.Index>=0 && e.Index<Items.Count)TextRenderer.DrawText(e.Graphics,Label(Items[e.Index]),Font,Rectangle.Inflate(e.Bounds,-8,0),LauncherStyle.Text,LabelFormat);
        base.OnDrawItem(e);
    }
    protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            if(Width<5 || Height<5)return;
            ControlShape.PaintSurface(g,this,Focused||DroppedDown?LauncherStyle.Accent:Color.FromArgb(110,145,145,145),DroppedDown,false);
            Color ink=Enabled?LauncherStyle.Text:LauncherStyle.Muted;
            TextRenderer.DrawText(g,Label(SelectedItem),Font,new Rectangle(9,0,Math.Max(1,Width-37),Height),ink,LabelFormat);
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int x=Width-17,y=Height/2;
            using(var pen=new Pen(ink,1.6f))g.DrawLines(pen,new[]{new Point(x-4,y-2),new Point(x,y+2),new Point(x+4,y-2)});

    }
    protected override void OnSelectedIndexChanged(EventArgs e){base.OnSelectedIndexChanged(e);Invalidate();}
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
}
static class LauncherStyle {
    // Shared visual roles for forms, preset cards and owner-drawn controls.
    internal static readonly Color Canvas = Color.FromArgb(12,12,12);
    internal static readonly Color Surface = Color.FromArgb(23,22,21);
    internal static readonly Color Field = Color.FromArgb(16,16,16);
    internal static readonly Color Hover = Color.FromArgb(33,33,33);
    internal static readonly Color Edge = Color.FromArgb(83,83,83);
    internal static Color Accent {get{return LauncherAppearance.IsDefault?Color.FromArgb(214,214,214):LauncherAppearance.Current;}}
    internal static Color Focus {get{return LauncherAppearance.IsDefault?Color.FromArgb(241,170,89):LauncherAppearance.Current;}}
    internal static Color Primary {get{return LauncherAppearance.IsDefault?Color.FromArgb(111,57,21):LauncherAppearance.Primary;}}
    internal static Color PrimaryHover {get{return LauncherAppearance.IsDefault?Color.FromArgb(134,70,25):LauncherAppearance.Hover;}}
    internal static Color PrimaryPressed {get{return LauncherAppearance.IsDefault?Color.FromArgb(88,43,17):LauncherAppearance.Pressed;}}
    internal static readonly Color AccentHover = Color.FromArgb(242,242,242);
    internal static readonly Color Ink = Color.FromArgb(23,19,12);
    internal static readonly Color Text = Color.FromArgb(245,243,238);
    internal static readonly Color Muted = Color.FromArgb(193,190,185);
    public static Font Font(float size){return new Font("Segoe UI",size);}
    public static void Icon(Button button,string name, bool light, Color? tint=null){
        using(var stream=typeof(LauncherStyle).Assembly.GetManifestResourceStream(name+".png"))
        using(var source=new Bitmap(stream)){
            var icon=new Bitmap(source,18,18);
            if(light)for(int y=0;y<icon.Height;y++)for(int x=0;x<icon.Width;x++)
                icon.SetPixel(x,y,Color.FromArgb(icon.GetPixel(x,y).A,tint??Color.Gainsboro));
            button.Image=icon;button.TextImageRelation=TextImageRelation.ImageBeforeText;
            button.Disposed+=delegate{icon.Dispose();};
        }
    }
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr handle,int msg,IntPtr w,IntPtr l);
    public static void TextPage(TextBox box,bool down){SendMessage(box.Handle,0x115,(IntPtr)(down?3:2),IntPtr.Zero);}
    public static void PageGrid(DataGridView grid){
        grid.ScrollBars=ScrollBars.None;
        var container=grid.Parent;
        var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true,WrapContents=true};
        var prev=new LauncherButton{Text="previous",FlatStyle=FlatStyle.Flat};
        var next=new LauncherButton{Text="next",FlatStyle=FlatStyle.Flat};
        var range=new Label{AutoSize=true,Anchor=AnchorStyles.Left,ForeColor=Color.Silver};
        bar.Controls.AddRange(new Control[]{prev,range,next});container.Controls.Add(bar);
        container.Controls.SetChildIndex(bar,1);
        Action refresh=delegate{
            if(grid.IsDisposed||!grid.IsHandleCreated)return;
            int first=Math.Max(0,grid.FirstDisplayedScrollingRowIndex), count=Math.Max(1,grid.DisplayedRowCount(false));
            int last=Math.Min(grid.RowCount,first+count);
            range.Text=(grid.RowCount==0?0:first+1)+" – "+last+" of "+grid.RowCount;
            prev.Enabled=first>0;next.Enabled=last<grid.RowCount;
        };
        Action<int> move=direction=>{
            grid.EndEdit();
            if(grid.RowCount>0)grid.FirstDisplayedScrollingRowIndex=Math.Max(0,Math.Min(grid.RowCount-1,grid.FirstDisplayedScrollingRowIndex+direction*Math.Max(1,grid.DisplayedRowCount(false))));
            refresh();
        };
        prev.Click+=delegate{move(-1);};next.Click+=delegate{move(1);};
        grid.Scroll+=delegate{refresh();};grid.SizeChanged+=delegate{refresh();};grid.VisibleChanged+=delegate{refresh();};
        grid.RowsAdded+=delegate{refresh();};grid.Paint+=delegate{if(range.Text=="")refresh();};
    }
}

sealed partial class Launcher {
    internal async Task<DialogResult> Inline(Form sheet,bool showHeaderBack=true){
        Control previous=pages.Controls.Cast<Control>().First(c=>c.Visible);
        bool homeEnabled=homeTab.Enabled,libraryEnabled=updatesTab.Enabled,settingsEnabled=settingsTab.Enabled;
        var done=new TaskCompletionSource<DialogResult>();
        var oldAccept=AcceptButton;var oldCancel=CancelButton;AcceptButton=null;CancelButton=null;
        sheet.TopLevel=false;sheet.FormBorderStyle=FormBorderStyle.None;sheet.Dock=DockStyle.Fill;
        var header=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true};
        Button back=null;
        if(showHeaderBack){
            back=Btn("← back");back.Click+=delegate{sheet.Close();};header.Controls.Add(back);
        }
        header.Controls.Add(new Label{Text=sheet.Text,AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(showHeaderBack?12:0,0,0,0)});
        var body=sheet.Controls[0];
        var frame=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty};
        frame.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        frame.RowStyles.Add(new RowStyle(SizeType.AutoSize));frame.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        sheet.Controls.Add(frame);frame.Controls.Add(header,0,0);frame.Controls.Add(body,0,1);
        sheet.Padding=new Padding(18,10,18,12);
        sheet.FormClosed+=delegate{
            var result=sheet.DialogResult;
            if(!Disposing && !IsDisposed)ChangeView(delegate{
                pages.Controls.Remove(sheet);previous.Visible=true;previous.BringToFront();
                homeTab.Enabled=homeEnabled;updatesTab.Enabled=libraryEnabled;settingsTab.Enabled=settingsEnabled;
                AcceptButton=oldAccept;CancelButton=oldCancel;
            });
            if(!IsDisposed && IsHandleCreated)BeginInvoke(new Action(()=>done.TrySetResult(result)));
            else done.TrySetResult(result);
        };
        ChangeView(delegate{
            pages.Controls.Add(sheet);sheet.BringToFront();sheet.Show();previous.Visible=false;homeTab.Enabled=updatesTab.Enabled=settingsTab.Enabled=false;
            if(back!=null)back.Focus();else sheet.SelectNextControl(null,true,true,true,false);
        });
        return await done.Task;
    }
}

internal sealed class LauncherAppearancePreferences {
    public string Accent {get;set;}
    public bool MatchGameBadge {get;set;}
}

static class LauncherAppearance {
    internal static readonly Color Default=Color.FromArgb(255,166,0);
    static Color current,primary,hover,pressed;
    static bool matchGameBadge;
    static LauncherAppearance(){Apply(Read(AppDomain.CurrentDomain.BaseDirectory));}
    internal static Color Current {get{return current;}}
    internal static Color Primary {get{return primary;}}
    internal static Color Hover {get{return hover;}}
    internal static Color Pressed {get{return pressed;}}
    internal static bool MatchGameBadge {get{return matchGameBadge;}}
    static void Apply(LauncherAppearancePreferences prefs){
        Color accent;
        current=TryColor(prefs.Accent,out accent)?accent:Default;
        matchGameBadge=prefs.MatchGameBadge;
        primary=Surface(.40);hover=Surface(.52);pressed=Surface(.31);
    }
    internal static bool IsDefault {get{return Current.ToArgb()==Default.ToArgb();}}
    internal static string Hex(Color color){return "#"+(color.ToArgb() & 0xffffff).ToString("X6",CultureInfo.InvariantCulture);}
    static double Linear(int channel){
        double x=channel/255.0;
        return x<=.04045?x/12.92:Math.Pow((x+.055)/1.055,2.4);
    }
    static double Light(Color c){return .2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);}
    internal static double Contrast(Color a,Color b){
        double x=Light(a),y=Light(b);
        return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);
    }
    internal static bool Allowed(Color c){return c.A==255 && Contrast(c,LauncherStyle.Ink)>=4.5;}
    internal static bool TryColor(string hex,out Color c){
        int rgb;
        if(hex!=null && hex.Length==7 && hex[0]=='#' &&
            Int32.TryParse(hex.Substring(1),NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out rgb)){
            c=Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);return Allowed(c);
        }
        c=Default;return false;
    }
    static Color Blend(Color a,Color b,double t){
        return Color.FromArgb((int)Math.Round(a.R+(b.R-a.R)*t),(int)Math.Round(a.G+(b.G-a.G)*t),(int)Math.Round(a.B+(b.B-a.B)*t));
    }
    static Color Surface(double intensity){
        Color accent=Current,result;
        do {result=Blend(LauncherStyle.Canvas,accent,intensity);intensity-=.025;}
        while(intensity>0 && Contrast(result,LauncherStyle.Text)<4.5);
        return result;
    }
    static string PreferencesPath(string root){return Path.Combine(root,"profile","appearance.json");}
    static LauncherAppearancePreferences Read(string root){
        var fallback=new LauncherAppearancePreferences{Accent=Hex(Default)};
        try{
            string path=PreferencesPath(root);Storage.NoLinks(Path.GetDirectoryName(path));
            var file=new FileInfo(path);
            if(!file.Exists){fallback.MatchGameBadge=true;return fallback;}
            if(file.Length>1024 || (file.Attributes&FileAttributes.ReparsePoint)!=0)return fallback;
            var prefs=new JavaScriptSerializer{MaxJsonLength=1024}.Deserialize<LauncherAppearancePreferences>(File.ReadAllText(path));
            Color c;
            return prefs!=null && TryColor(prefs.Accent,out c)?prefs:fallback;
        }catch(IOException){return fallback;}catch(UnauthorizedAccessException){return fallback;}
        catch(ArgumentException){return fallback;}catch(InvalidOperationException){return fallback;}
    }
    internal static void Save(string root,Color accent,bool matchGame){
        if(!Allowed(accent))throw new ArgumentException("Choose a brighter accent so the badge and highlights stay readable.");
        string path=PreferencesPath(root),directory=Path.GetDirectoryName(path);
        Storage.NoLinks(directory);Directory.CreateDirectory(directory);
        if(File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("Could not save appearance to a linked profile file.");
        var prefs=new LauncherAppearancePreferences{Accent=Hex(accent),MatchGameBadge=matchGame};
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var writer=new StreamWriter(new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)))writer.Write(new JavaScriptSerializer().Serialize(prefs));
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            Apply(prefs);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal static Bitmap Recolor(Bitmap source,Color accent){
        Bitmap changed=new Bitmap(source.Width,source.Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        try{
            for(int y=0;y<changed.Height;y++)for(int x=0;x<changed.Width;x++){
                Color c=source.GetPixel(x,y);
                int chroma=c.R-c.B;
                // Rotate the chroma of the gold only. Keep grayscale logo ink, white star, shading and alpha.
                float hue=c.GetHue();
                if(accent.ToArgb()!=Default.ToArgb() && c.A>0 && chroma>8 && hue>=28 && hue<=52){
                    double t=chroma/255.0;
                    changed.SetPixel(x,y,Color.FromArgb(c.A,c.B+(int)Math.Round(accent.R*t),c.B+(int)Math.Round(accent.G*t),c.B+(int)Math.Round(accent.B*t)));
                }else changed.SetPixel(x,y,c);
            }
            return changed;
        }catch{changed.Dispose();throw;}
    }
    internal static Bitmap Badge(Color accent){
        using(var stream=typeof(LauncherAppearance).Assembly.GetManifestResourceStream("larp-badge.png"))
        using(var original=new Bitmap(stream))return accent.ToArgb()==Default.ToArgb()?(Bitmap)original.Clone():Recolor(original,accent);
    }
    internal static byte[] BadgeIconBytes(Color accent){
        if(accent.ToArgb()==Default.ToArgb()){
            using(var source=typeof(LauncherAppearance).Assembly.GetManifestResourceStream("larp.ico"))
            using(var stock=new MemoryStream()){source.CopyTo(stock);return stock.ToArray();}
        }
        // Don't serialize a GDI HICON. On some Remote Desktop/display contexts that path
        // quantizes the custom accent into the device palette before it reaches Explorer.
        var sizes=new[]{16,24,32,40,48,64,96,128};
        using(var badge=Badge(accent))
        using(var stream=new MemoryStream())
        using(var writer=new BinaryWriter(stream)){
            writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);
            int offset=6+16*sizes.Length;
            foreach(int n in sizes){
                int bytes=40+n*n*4+((n+31)/32)*4*n;
                writer.Write((byte)n);writer.Write((byte)n);writer.Write((byte)0);writer.Write((byte)0);
                writer.Write((ushort)1);writer.Write((ushort)32);
                writer.Write(bytes);writer.Write(offset);offset+=bytes;
            }
            foreach(int n in sizes)using(var frame=new Bitmap(n,n,System.Drawing.Imaging.PixelFormat.Format32bppArgb)){
                using(var g=Graphics.FromImage(frame)){
                    g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                    g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                    g.DrawImage(badge,new Rectangle(0,0,n,n),0,0,badge.Width,badge.Height,GraphicsUnit.Pixel);
                }
                writer.Write(40);writer.Write(n);writer.Write(n*2);
                writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(0);writer.Write(n*n*4);
                writer.Write(0);writer.Write(0);writer.Write(0);writer.Write(0);
                int stride=((n+31)/32)*4;var and=new byte[n*stride];
                for(int y=n-1;y>=0;y--)for(int x=0;x<n;x++){
                    Color p=frame.GetPixel(x,y);
                    writer.Write(p.B);writer.Write(p.G);writer.Write(p.R);writer.Write(p.A);
                    if(p.A==0)and[(n-1-y)*stride+x/8]|=(byte)(0x80>>(x%8));
                }
                writer.Write(and);
            }
            writer.Flush();return stream.ToArray();
        }
    }
    internal static Icon BadgeIcon(Color accent){
        if(accent.ToArgb()==Default.ToArgb())return new Icon(typeof(LauncherAppearance),"larp.ico");
        using(var stream=new MemoryStream(BadgeIconBytes(accent)))
        using(var icon=new Icon(stream,64,64))return (Icon)icon.Clone();
    }
}
