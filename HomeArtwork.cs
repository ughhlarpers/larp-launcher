using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// Stored separately from the portable profile so upgrading or reverting does not migrate presets.
internal sealed class ArtworkChoice {
    public int Scene=2;
    public double X=.53, Y=.31, Zoom=1;
    public string Photo;
    internal Bitmap Image() {
        if (String.IsNullOrEmpty(Photo)) return MenuArtwork.Load(Scene);
        using(var stream=new MemoryStream(Convert.FromBase64String(Photo)))
        using(var img=System.Drawing.Image.FromStream(stream,false,true)) {
            if(img.Width>1920 || img.Height>1920)throw new ArgumentException("Saved banner exceeds the expected dimensions.");
            return new Bitmap(img);
        }
    }
}

internal static class HomeArtwork {
    const int MaxDocument=5*1024*1024;
    static string FileAt(string root){return Path.Combine(root,"profile","home-art.json");}
    static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=MaxDocument};}
    internal static ArtworkChoice Load(string root) {
        try {
            var file=new FileInfo(FileAt(root));
            if(file.Exists && file.Length<MaxDocument) {
                var a=Json().Deserialize<ArtworkChoice>(File.ReadAllText(file.FullName));
                if(a!=null && (a.Scene==2 || a.Scene==4 || a.Scene==23) && a.Zoom>=1 && a.Zoom<=3 &&
                    a.X>=0 && a.X<=1 && a.Y>=0 && a.Y<=1)return a;
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(InvalidOperationException){}
        return new ArtworkChoice();
    }
    internal static void Save(string root,ArtworkChoice art) {
        var path=FileAt(root);
        var text=Json().Serialize(art);
        if(text.Length>=MaxDocument)throw new IOException("Choose a smaller image.");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(temp,text);
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal static RectangleF Position(Size viewport,Size image,ArtworkChoice choice){
        int inset=ArtInset(viewport.Width,choice);
        double scale=Math.Max((double)(viewport.Width-inset)/image.Width,(double)viewport.Height/image.Height)*choice.Zoom;
        float w=(float)(image.Width*scale),h=(float)(image.Height*scale);
        return new RectangleF(inset+(float)((viewport.Width-inset-w)*choice.X),(float)((viewport.Height-h)*choice.Y),w,h);
    }
    static int ArtInset(int width,ArtworkChoice choice) {
        if(choice.Photo!=null)return 0;
        return (int)(width*(width<=620?.04:.19));
    }
    static void DrawPhoto(Graphics g,Size size,Bitmap image,ArtworkChoice choice) {
        var position=Rectangle.Round(Position(size,image.Size,choice));
        using(var background=new SolidBrush(Color.FromArgb(8,8,8)))
            g.FillRectangle(background,new Rectangle(Point.Empty,size));
        if(choice.Photo!=null){g.DrawImage(image,position);return;}
        using(var attributes=new ImageAttributes()){
            var color=new ColorMatrix(new[]{
                new[]{.307f,.128f,.128f,0f,0f},new[]{.430f,.609f,.430f,0f,0f},new[]{.043f,.043f,.222f,0f,0f},
                new[]{0f,0f,0f,.78f,0f},new[]{0f,0f,0f,0f,1f}});
            attributes.SetColorMatrix(color);attributes.SetWrapMode(WrapMode.TileFlipXY);
            g.DrawImage(image,position,0,0,image.Width,image.Height,GraphicsUnit.Pixel,attributes);
            if(position.Left>0){
                var edge=new Rectangle(position.Left,0,Math.Max(1,size.Width/5),size.Height);
                using(var fade=new LinearGradientBrush(edge,Color.FromArgb(8,8,8),Color.FromArgb(0,8,8,8),0f))
                    g.FillRectangle(fade,edge);
            }
        }
    }
    static void Shade(Graphics g,Rectangle area,float angle,float[] stops,int[] opacity) {
        var colors=Array.ConvertAll(opacity,a=>Color.FromArgb(a,9,9,9));
        using(var brush=new LinearGradientBrush(area,colors[0],colors[colors.Length-1],angle)){
            brush.InterpolationColors=new ColorBlend{Positions=stops,Colors=colors};
            g.FillRectangle(brush,area);
        }
    }
    internal static Bitmap Banner(Size size,int top,Bitmap img,ArtworkChoice choice) {
        var result=new Bitmap(size.Width,size.Height);
        var panel=new Size(size.Width,Math.Max(1,size.Height-top));
        var rect=new Rectangle(Point.Empty,panel);
        using(var g=Graphics.FromImage(result)){
            g.Clear(Color.FromArgb(9,9,9));
            g.TranslateTransform(0,top);
            g.SetClip(rect);
            g.InterpolationMode=InterpolationMode.HighQualityBilinear;
            DrawPhoto(g,panel,img,choice);
            Shade(g,rect,90f,new[]{0f,.33f,.63f,.9f,1f},new[]{23,0,46,163,235});
            Shade(g,rect,0f,new[]{0f,.04f,.19f,.39f,.69f,1f},new[]{255,255,245,184,23,38});
        }
        return result;
    }
    internal static string ReadPhoto(string file){
        using(var src=File.OpenRead(file)){
            if(src.Length==0 || src.Length>24*1024*1024)throw new IOException("Choose a PNG or JPEG under 24 MB.");
            using(var img=Image.FromStream(src,false,true)){
                if(!(img.RawFormat.Equals(ImageFormat.Png)||img.RawFormat.Equals(ImageFormat.Jpeg)) ||
                    (long)img.Width*img.Height>60000000)throw new IOException("Choose a PNG or JPEG under 60 megapixels.");
                double scale=Math.Min(1,1920.0/Math.Max(img.Width,img.Height));
                using(var result=new Bitmap(Math.Max(1,(int)(img.Width*scale)),Math.Max(1,(int)(img.Height*scale))))
                using(var g=Graphics.FromImage(result))
                using(var encoded=new MemoryStream()){
                    g.Clear(Color.Black);g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.DrawImage(img,new Rectangle(Point.Empty,result.Size));result.Save(encoded,ImageFormat.Jpeg);
                    return Convert.ToBase64String(encoded.ToArray());
                }
            }
        }
    }
    sealed class Crop : Control {
        internal readonly ArtworkChoice Draft;
        readonly Size bannerSize;
        Bitmap photo;
        Point drag;
        public Crop(ArtworkChoice choice,Size banner){
            Draft=choice;bannerSize=banner;DoubleBuffered=true;TabStop=true;AccessibleName="Banner crop. Drag or use the arrow keys to move.";
            Cursor=Cursors.SizeAll;Dock=DockStyle.Fill;Reload();
        }
        internal void Reload(){
            Bitmap next=Draft.Image();if(photo!=null)photo.Dispose();photo=next;Invalidate();
        }
        Rectangle Frame(){
            double scale=Math.Min((double)Width/Math.Max(1,bannerSize.Width),(double)Height/Math.Max(1,bannerSize.Height));
            int w=Math.Max(1,(int)Math.Round(bannerSize.Width*scale)),h=Math.Max(1,(int)Math.Round(bannerSize.Height*scale));
            return new Rectangle((Width-w)/2,(Height-h)/2,w,h);
        }
        void Pan(int dx,int dy){
            var frame=Frame();
            var r=Position(frame.Size,photo.Size,Draft);
            float available=frame.Width-ArtInset(frame.Width,Draft);
            if(r.Width>available+1)Draft.X=Math.Max(0,Math.Min(1,Draft.X-dx/(r.Width-available)));
            if(r.Height>frame.Height+1)Draft.Y=Math.Max(0,Math.Min(1,Draft.Y-dy/(r.Height-frame.Height)));
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e){
            if(ClientSize.Width==0 || ClientSize.Height==0)return;
            var frame=Frame();
            e.Graphics.Clear(Color.FromArgb(15,15,15));
            var state=e.Graphics.Save();
            e.Graphics.SetClip(frame);e.Graphics.TranslateTransform(frame.X,frame.Y);
            e.Graphics.InterpolationMode=InterpolationMode.HighQualityBilinear;
            DrawPhoto(e.Graphics,frame.Size,photo,Draft);
            e.Graphics.Restore(state);
            if(Focused)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(frame,-2,-2));
        }
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button==MouseButtons.Left && Frame().Contains(e.Location)){Focus();Capture=true;drag=e.Location;}}
        protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(Capture){Pan(e.X-drag.X,e.Y-drag.Y);drag=e.Location;}}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);Capture=false;}
        protected override bool IsInputKey(Keys key){Keys k=key&Keys.KeyCode;return (k>=Keys.Left && k<=Keys.Down)||base.IsInputKey(key);}
        protected override void OnKeyDown(KeyEventArgs e){
            int amount=e.Shift?24:6;
            if(e.KeyCode==Keys.Left)Pan(-amount,0);else if(e.KeyCode==Keys.Right)Pan(amount,0);
            else if(e.KeyCode==Keys.Up)Pan(0,-amount);else if(e.KeyCode==Keys.Down)Pan(0,amount);else{base.OnKeyDown(e);return;}
            e.Handled=true;
        }
        protected override void Dispose(bool disposing){if(disposing && photo!=null)photo.Dispose();base.Dispose(disposing);}
    }
    internal static async Task Edit(Launcher owner,string root){
        var draft=Load(root);
        using(var sheet=new LauncherWindow{Text="Home artwork",Font=owner.Font}){
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(10),ColumnCount=1,RowCount=4};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            sheet.Controls.Add(layout);
            var picks=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true};
            var choices=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=150,AccessibleName="Home artwork"};
            choices.Items.AddRange(new[]{"At the plaza","On the water","Night out"});
            var scenes=new[]{2,4,23};string imported=draft.Photo;
            if(imported!=null)choices.Items.Add("My screenshot");
            choices.SelectedIndex=imported!=null?3:Array.IndexOf(scenes,draft.Scene);
            var choose=new LauncherButton{Text="Choose screenshot…",AutoSize=true};
            picks.Controls.Add(choices);picks.Controls.Add(choose);layout.Controls.Add(picks,0,0);
            Crop crop;
            try{crop=new Crop(draft,owner.BannerSize);}catch(Exception ex){
                if(!(ex is ArgumentException) && !(ex is FormatException) && !(ex is OutOfMemoryException) &&
                    !(ex is System.Runtime.InteropServices.ExternalException))throw;
                draft=new ArtworkChoice();crop=new Crop(draft,owner.BannerSize);imported=null;choices.SelectedIndex=0;
                if(choices.Items.Count==4)choices.Items.RemoveAt(3);
            }
            layout.Controls.Add(crop,0,1);
            var adjust=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};
            var zoom=new TrackBar{Minimum=100,Maximum=300,Value=(int)(draft.Zoom*100),TickStyle=TickStyle.None,Width=160,AccessibleName="Zoom"};
            var percent=new Label{AutoSize=true,Anchor=AnchorStyles.Left,Text=zoom.Value+"%"};
            adjust.Controls.Add(new Label{AutoSize=true,Anchor=AnchorStyles.Left,Text="Drag to frame · Zoom"});adjust.Controls.Add(zoom);adjust.Controls.Add(percent);layout.Controls.Add(adjust,0,2);
            zoom.ValueChanged+=delegate{crop.Draft.Zoom=zoom.Value/100.0;percent.Text=zoom.Value+"%";crop.Invalidate();};
            choices.SelectedIndexChanged+=delegate{
                int i=choices.SelectedIndex;if(i<0)return;
                crop.Draft.Photo=i==3?imported:null;crop.Draft.Scene=i==3?2:scenes[i];
                crop.Draft.X=i==3?.5:.53;crop.Draft.Y=i==3?.5:.31;crop.Draft.Zoom=1;zoom.Value=100;crop.Reload();
            };
            choose.Click+=delegate{
                using(var dlg=new OpenFileDialog{Title="Choose home artwork",Filter="Photos (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg"}){
                    if(dlg.ShowDialog(sheet)!=DialogResult.OK)return;
                    try{imported=ReadPhoto(dlg.FileName);if(choices.Items.Count==3)choices.Items.Add("My screenshot");
                        choices.SelectedIndex=-1;choices.SelectedIndex=3;}
                    catch(Exception ex){MessageBox.Show(sheet,"The image could not be loaded. "+ex.Message,"Home artwork");}
                }
            };
            var actions=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};
            var apply=new LauncherButton{AutoSize=true,Text="Apply artwork"};var cancel=new LauncherButton{AutoSize=true,Text="Cancel"};
            apply.Click+=delegate{try{Save(root,crop.Draft);sheet.DialogResult=DialogResult.OK;sheet.Close();}
                catch(IOException ex){MessageBox.Show(sheet,ex.Message,"Home artwork");}catch(UnauthorizedAccessException ex){MessageBox.Show(sheet,ex.Message,"Home artwork");}};
            cancel.Click+=delegate{sheet.Close();};actions.Controls.Add(apply);actions.Controls.Add(cancel);layout.Controls.Add(actions,0,3);
            await owner.ArtworkSheet(sheet);
        }
    }
}

sealed partial class Launcher {
    internal Task<DialogResult> ArtworkSheet(Form sheet){return Inline(sheet);}
    protected override int ArtworkTop {get{return pages==null?0:Math.Max(0,Math.Min(ClientSize.Height-1,pages.Top));}}
    internal Size BannerSize {get{return new Size(ClientSize.Width,Math.Max(1,ClientSize.Height-ArtworkTop));}}
}
