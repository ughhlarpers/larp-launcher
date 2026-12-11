using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// Stored separately from the portable profile so upgrading or reverting does not migrate presets.
internal sealed class ArtworkChoice {
    public int Scene=0;
    public double X=.53, Y=.31, Zoom=1;
    public string Photo;
    internal bool HasArtwork {get{return Scene>0 || !String.IsNullOrEmpty(Photo);}}
    internal Bitmap Image() {
        if (String.IsNullOrEmpty(Photo)) return Scene==0?null:MenuArtwork.Load(Scene);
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
                if(a!=null && (a.Scene==0 || MenuArtwork.SupportsHome(a.Scene)) && a.Zoom>=1 && a.Zoom<=3 &&
                    a.X>=0 && a.X<=1 && a.Y>=0 && a.Y<=1){
                    if(String.IsNullOrEmpty(a.Photo))a.Photo=null;
                    return a;
                }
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

        using(var background=new SolidBrush(Color.FromArgb(8,8,8)))
            g.FillRectangle(background,new Rectangle(Point.Empty,size));
        if(image==null)return;
        var position=Rectangle.Round(Position(size,image.Size,choice));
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
            if(img==null)return result;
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
        using(var src=File.OpenRead(file))return NormalizePhoto(src);
    }
    static string NormalizePhoto(Stream src){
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
            if(photo==null)return;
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
            if(photo==null)TextRenderer.DrawText(e.Graphics,"No home artwork",Font,frame,LauncherStyle.Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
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
    sealed class ArtworkOption {
        internal readonly string Label,File,Photo,Digest,Original;
        internal readonly int Scene;
        internal ArtworkOption(string label,int scene,string file=null,string photo=null,string digest=null,string original=null){
            Label=label;Scene=scene;File=file;Photo=photo;Digest=digest;Original=original;
        }
        public override string ToString(){return Label;}
        internal string Read(){
            if(File==null)return Photo;
            if(Digest==null)return ReadPhoto(File);
            var file=new FileInfo(File);
            if(file.Length<=0 || file.Length>(MaxDocument*3L/4-1024))throw new IOException("The library image has an invalid size.");
            byte[] payload=System.IO.File.ReadAllBytes(File);
            if(!String.Equals(ContentHash(payload),Digest,StringComparison.OrdinalIgnoreCase))throw new IOException("The library image no longer matches its original import.");
            return Convert.ToBase64String(payload);
        }
    }

    const int LibraryLimit=200;
    static string LibraryFolder(string root){return Path.Combine(root,"profile","artwork-library");}
    static string ContentHash(byte[] bytes){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
    }
    static bool IsHash(string s){return s.Length==64 && s.All(Uri.IsHexDigit);}
    static void CheckLibraryPath(string path){
        for(var current=new DirectoryInfo(path);current!=null;current=current.Parent)
            if(current.Exists && (current.Attributes&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Artwork library cannot use a linked folder.");
    }
    static ArtworkOption[] ManagedArtwork(string root){
        var path=LibraryFolder(root);
        CheckLibraryPath(path);
        if(!Directory.Exists(path))return new ArtworkOption[0];
        var result=new List<ArtworkOption>();
        foreach(string file in FolderPhotos(path)){
            string stem=Path.GetFileNameWithoutExtension(file);
            if(stem.Length<132 || stem[64]!='-' || stem.Substring(129,2)!="--")continue;
            string digest=stem.Substring(0,64),original=stem.Substring(65,64);
            if(IsHash(digest) && IsHash(original))
                result.Add(new ArtworkOption(stem.Substring(131),0,file,null,digest,original));
        }
        return result.GroupBy(item=>item.Digest,StringComparer.OrdinalIgnoreCase).Select(group=>group.First())
            .OrderBy(item=>item.Label,StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
    static string FileDigest(string source){
        var file=new FileInfo(source);
        if(!file.Exists || file.Length==0 || file.Length>24L*1024*1024 ||
            (file.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Choose a local PNG or JPEG no larger than 24 MB.");
        return Imports.Hash(source);
    }
    static readonly Lazy<Dictionary<string,int>> BuiltInHashes=new Lazy<Dictionary<string,int>>(delegate{
        var result=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        using(var stream=typeof(MenuArtwork).Assembly.GetManifestResourceStream("menu-art.zip"))
        using(var zip=new System.IO.Compression.ZipArchive(stream,System.IO.Compression.ZipArchiveMode.Read))
        using(var sha=SHA256.Create()){
            foreach(int id in MenuArtwork.HomeScenes){
                var entry=zip.GetEntry(id.ToString("00",System.Globalization.CultureInfo.InvariantCulture)+".jpg");
                using(var input=entry.Open())result[BitConverter.ToString(sha.ComputeHash(input)).Replace("-","")]=id;
            }
        }
        return result;
    });
    static string ArtworkLabel(string source,string digest){
        string label=new String(Path.GetFileNameWithoutExtension(source).Take(48)
            .Select(c=>Char.IsLetterOrDigit(c) || c=='-' || c=='_' || c==' '?c:' ').ToArray()).Trim();
        return label.Length==0?"Screenshot":label;
    }
    internal sealed class ArtworkImportResult {
        public int Added,Duplicate,Skipped,ExistingScene;
        public string FirstDigest,Failed;
    }
    static readonly object LibraryGate=new object();
    internal static ArtworkImportResult ImportPhotos(string root,string[] sources){
        lock(LibraryGate)return ImportPhotosCore(root,sources);
    }
    static ArtworkImportResult ImportPhotosCore(string root,string[] sources){
        var result=new ArtworkImportResult();
        var path=LibraryFolder(root);
        var stored=ManagedArtwork(root).ToList();
        foreach(string source in sources.Take(LibraryLimit)){
            try{
                string original=FileDigest(source);int scene;
                if(BuiltInHashes.Value.TryGetValue(original,out scene)){
                    result.Duplicate++;if(result.FirstDigest==null)result.ExistingScene=scene;continue;
                }
                var existing=stored.FirstOrDefault(item=>String.Equals(item.Original,original,StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(item.Digest,original,StringComparison.OrdinalIgnoreCase));
                if(existing!=null){
                    result.Duplicate++;if(result.FirstDigest==null)result.FirstDigest=existing.Digest;continue;
                }
                byte[] payload=Convert.FromBase64String(ReadPhoto(source));string key=ContentHash(payload);
                existing=stored.FirstOrDefault(item=>String.Equals(item.Digest,key,StringComparison.OrdinalIgnoreCase));
                if(existing!=null){
                    result.Duplicate++;if(result.FirstDigest==null)result.FirstDigest=existing.Digest;continue;
                }
                if(stored.Count>=LibraryLimit){result.Skipped++;result.Failed="The library holds up to 200 images.";break;}
                if(payload.Length>(MaxDocument*3L/4-1024))throw new IOException("Choose a smaller image.");
                string label=ArtworkLabel(source,original);
                CheckLibraryPath(path);Directory.CreateDirectory(path);
                string target=Path.Combine(path,key+"-"+original+"--"+label+".jpg");
                string temp=Path.Combine(path,Guid.NewGuid().ToString("N")+".tmp");
                try{
                    File.WriteAllBytes(temp,payload);
                    File.Move(temp,target);
                }finally{if(File.Exists(temp))File.Delete(temp);}
                stored.Add(new ArtworkOption(label,0,target,null,key,original));
                result.Added++;if(result.FirstDigest==null)result.FirstDigest=key;
            }catch(Exception ex){
                if(!ArtworkError(ex))throw;
                result.Skipped++;if(result.Failed==null)result.Failed=ex.Message;
            }
        }
        return result;
    }

    static void RefreshLibrary(string root,List<ArtworkOption> output){
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var item in ManagedArtwork(root)){
            if(seen.Contains(item.Digest) || seen.Contains(item.Original))continue;
            output.Add(item);seen.Add(item.Digest);seen.Add(item.Original);
        }
        // Support user-supplied images already stored beside a portable copy, without writing to that directory.
        string folder=Path.Combine(root,"Artwork");
        if(!Directory.Exists(folder) || (File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)return;
        foreach(string file in FolderPhotos(folder)){
            try{
                string digest=FileDigest(file);
                if(!BuiltInHashes.Value.ContainsKey(digest) && seen.Add(digest))
                    output.Add(new ArtworkOption(ArtworkLabel(file,digest),0,file));
            }catch(Exception ex){if(!ArtworkError(ex))throw;}
        }
    }

    internal static string[] FolderPhotos(string directory){
        return Directory.EnumerateFiles(directory).Take(2048).Where(file=>{
            string ext=Path.GetExtension(file);
            return (ext.Equals(".png",StringComparison.OrdinalIgnoreCase) ||
                ext.Equals(".jpg",StringComparison.OrdinalIgnoreCase) ||
                ext.Equals(".jpeg",StringComparison.OrdinalIgnoreCase)) &&
                (File.GetAttributes(file)&FileAttributes.ReparsePoint)==0;
        }).OrderBy(Path.GetFileName,StringComparer.CurrentCultureIgnoreCase).Take(200).ToArray();
    }

    static bool ArtworkError(Exception ex){
        return ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException ||
            ex is FormatException || ex is OutOfMemoryException || ex is System.Runtime.InteropServices.ExternalException;
    }

    sealed class ArtworkButton : LauncherButton {
        internal ArtworkButton(string text,string name){
            Text=text;Name=name;AutoSize=true;TabStop=true;
        }
        public override Size GetPreferredSize(Size proposed){
            var label=TextRenderer.MeasureText(Text,Font);
            return new Size(label.Width+26,Math.Max(36,label.Height+16));
        }
    }

    sealed class ZoomSlider : Control {
        int value=100;
        internal ZoomSlider(){
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);
            AccessibleName="Zoom";AccessibleRole=AccessibleRole.Slider;AccessibleDescription="Use the arrow keys to zoom.";
            Name="homeArtZoom";Size=new Size(156,36);TabStop=true;Cursor=Cursors.Hand;
        }
        internal int Value {
            get{return value;}
            set{
                int next=Math.Max(100,Math.Min(300,value));if(next==this.value)return;
                this.value=next;Invalidate();AccessibilityNotifyClients(AccessibleEvents.ValueChange,-1);
                if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty);
            }
        }
        internal event EventHandler ValueChanged;
        protected override AccessibleObject CreateAccessibilityInstance(){return new ZoomAccess(this);}
        sealed class ZoomAccess : ControlAccessibleObject {
            readonly ZoomSlider slider;
            internal ZoomAccess(ZoomSlider control):base(control){slider=control;}
            public override string Value {get{return slider.Value+"%";}set{int parsed;if(Int32.TryParse((value??"").Trim().TrimEnd('%'),out parsed))slider.Value=parsed;}}
        }
        int Span{get{return Math.Max(1,Width-20);}}
        protected override void OnPaint(PaintEventArgs e){
            e.Graphics.Clear(LauncherStyle.Canvas);
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            int y=Height/2,x=10+Span*(Value-100)/200;
            using(var track=new Pen(LauncherStyle.Edge,3))e.Graphics.DrawLine(track,10,y,10+Span,y);
            using(var active=new Pen(LauncherStyle.Muted,3))e.Graphics.DrawLine(active,10,y,x,y);
            using(var knob=new SolidBrush(Focused?LauncherStyle.Text:LauncherStyle.Muted))e.Graphics.FillEllipse(knob,x-5,y-5,10,10);
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-2,-2),LauncherStyle.Text,LauncherStyle.Canvas);
        }
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
        void SetFromPointer(int x){Value=100+(int)Math.Round(200.0*(Math.Max(0,Math.Min(Span,x-10)))/Span);}
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);if(e.Button==MouseButtons.Left){Focus();Capture=true;SetFromPointer(e.X);}
        }
        protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(Capture)SetFromPointer(e.X);}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(e.Button==MouseButtons.Left)Capture=false;}
        protected override bool IsInputKey(Keys key){
            switch(key&Keys.KeyCode){
                case Keys.Left:case Keys.Right:case Keys.Up:case Keys.Down:case Keys.Home:case Keys.End:case Keys.PageUp:case Keys.PageDown:return true;
                default:return base.IsInputKey(key);
            }
        }
        protected override void OnKeyDown(KeyEventArgs e){
            switch(e.KeyCode){
                case Keys.Left:case Keys.Down:Value-=5;break;
                case Keys.Right:case Keys.Up:Value+=5;break;
                case Keys.Home:Value=100;break;
                case Keys.End:Value=300;break;
                case Keys.PageDown:Value-=25;break;
                case Keys.PageUp:Value+=25;break;
                default:base.OnKeyDown(e);return;
            }
            e.Handled=true;
        }
    }

    internal static Form Editor(string root,Font font,Size banner){
        var draft=Load(root);
        Crop crop;
        try{crop=new Crop(draft,banner);}catch(Exception ex){
            if(!ArtworkError(ex))throw;
            draft=new ArtworkChoice();crop=new Crop(draft,banner);
        }
        var sheet=new LauncherWindow{Text="Home artwork",Font=font,BackColor=LauncherStyle.Canvas,ForeColor=LauncherStyle.Text,KeyPreview=true};
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(8),ColumnCount=1,RowCount=5,BackColor=LauncherStyle.Canvas};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        sheet.Controls.Add(layout);
        var choices=new LauncherDropdown{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill,
            MaximumSize=new Size(480,0),AccessibleName="Home artwork",Name="homeArtChoices",BackColor=LauncherStyle.Field,ForeColor=LauncherStyle.Text};
        ArtworkOption active=new ArtworkOption("No artwork",0);
        choices.Items.Add(active);
        foreach(int scene in MenuArtwork.HomeScenes){
            string label=MenuArtwork.HomeLabel(scene);
            var option=new ArtworkOption(label,scene);
            choices.Items.Add(option);
            if(scene==draft.Scene)active=option;
        }
        var localItems=new List<ArtworkOption>();
        try{RefreshLibrary(root,localItems);}
        catch(Exception ex){if(!ArtworkError(ex))throw;}
        choices.Items.AddRange(localItems.ToArray());
        if(draft.Photo!=null){
            string selected=ContentHash(Convert.FromBase64String(draft.Photo));
            active=localItems.FirstOrDefault(item=>String.Equals(item.Digest,selected,StringComparison.OrdinalIgnoreCase));
            if(active==null){active=new ArtworkOption("Saved screenshot",0,null,draft.Photo);choices.Items.Add(active);}
        }
        choices.SelectedItem=active;
        var choose=new ArtworkButton("Import screenshot","homeArtChoose");
        var folder=new ArtworkButton("Import image folder","homeArtFolder");

        var picks=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true};
        picks.Controls.AddRange(new Control[]{choose,folder});
        layout.Controls.Add(choices,0,0);layout.Controls.Add(picks,0,1);layout.Controls.Add(crop,0,2);

        var adjust=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,WrapContents=true};
        var zoom=new ZoomSlider{Value=(int)Math.Round(draft.Zoom*100)};
        var percent=new Label{AutoSize=true,Anchor=AnchorStyles.Left,Text=zoom.Value+"%"};
        adjust.Controls.Add(new Label{AutoSize=true,Anchor=AnchorStyles.Left,Text="Drag to frame / Zoom"});
        adjust.Controls.Add(zoom);adjust.Controls.Add(percent);layout.Controls.Add(adjust,0,3);
        zoom.Enabled=draft.HasArtwork;
        zoom.ValueChanged+=delegate{crop.Draft.Zoom=zoom.Value/100.0;percent.Text=zoom.Value+"%";crop.Invalidate();};
        bool changing=false;
        choices.SelectedIndexChanged+=delegate{
            var target=choices.SelectedItem as ArtworkOption;
            if(changing || target==null || target==active)return;
            var oldPhoto=crop.Draft.Photo;int oldScene=crop.Draft.Scene;
            try{
                string photo=target.Read();
                crop.Draft.Photo=photo;crop.Draft.Scene=target.Scene;crop.Reload();
            }catch(Exception ex){
                crop.Draft.Photo=oldPhoto;crop.Draft.Scene=oldScene;
                if(!ArtworkError(ex))throw;
                changing=true;try{choices.SelectedItem=active;}finally{changing=false;}
                MessageBox.Show(sheet,"The image could not be loaded. "+ex.Message,"Home artwork");
                return;
            }
            bool isPhoto=crop.Draft.Photo!=null;
            crop.Draft.X=isPhoto?.5:.53;crop.Draft.Y=isPhoto?.5:.31;crop.Draft.Zoom=1;zoom.Value=100;zoom.Enabled=crop.Draft.HasArtwork;crop.Invalidate();
            active=target;
        };
        var importStatus=new Label{AutoSize=true,Anchor=AnchorStyles.Left,MaximumSize=new Size(440,0),ForeColor=LauncherStyle.Muted};
        adjust.Controls.Add(importStatus);
        Action<string[]> import=async sources=>{
            choose.Enabled=folder.Enabled=false;importStatus.Text="Importing locally...";
            ArtworkImportResult result;
            try{result=await Task.Run(()=>ImportPhotos(root,sources));}
            catch(Exception ex){
                if(sheet.IsDisposed)return;
                choose.Enabled=folder.Enabled=true;importStatus.Text=ex.Message;return;
            }
            if(sheet.IsDisposed)return;
            choose.Enabled=folder.Enabled=true;
            try{
                var list=new List<ArtworkOption>();RefreshLibrary(root,list);
                changing=true;
                try{
                    if(localItems.Contains(active)){
                        var preserved=list.FirstOrDefault(item=>item.File==active.File);
                        if(preserved==null){
                            preserved=new ArtworkOption("Current screenshot",0,null,crop.Draft.Photo);
                            choices.Items.Add(preserved);
                        }
                        active=preserved;
                    }
                    foreach(var item in localItems)choices.Items.Remove(item);
                    localItems=list;choices.Items.AddRange(localItems.ToArray());choices.SelectedItem=active;
                }finally{changing=false;}
                ArtworkOption first=null;
                if(result.FirstDigest!=null)first=localItems.FirstOrDefault(item=>item.Digest==result.FirstDigest);
                else if(result.ExistingScene>0)first=choices.Items.Cast<ArtworkOption>().FirstOrDefault(item=>item.Scene==result.ExistingScene);
                if(first!=null)choices.SelectedItem=first;
                importStatus.Text=result.Added+" added, "+result.Duplicate+" already available, "+result.Skipped+" skipped";
                if(result.Failed!=null)importStatus.Text+=". "+result.Failed;
            }catch(Exception ex){if(!ArtworkError(ex))throw;importStatus.Text=ex.Message;}
        };
        choose.Click+=delegate{
            using(var dlg=new OpenFileDialog{Title="Import home artwork",Filter="Photos (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg"}){
                if(dlg.ShowDialog(sheet)==DialogResult.OK)import(new[]{dlg.FileName});
            }
        };
        folder.Click+=delegate{
            using(var dlg=new FolderBrowserDialog{Description="Choose a folder of PNG or JPEG loading screens to add to your local library.",ShowNewFolderButton=false}){
                if(dlg.ShowDialog(sheet)!=DialogResult.OK)return;
                try{
                    var images=FolderPhotos(dlg.SelectedPath);
                    if(images.Length==0){importStatus.Text="No PNG or JPEG images in that folder.";return;}
                    import(images);
                }catch(Exception ex){if(!ArtworkError(ex))throw;importStatus.Text=ex.Message;}
            }
        };

        var actions=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,WrapContents=true};
        var apply=new ArtworkButton("Apply artwork","homeArtApply");var cancel=new ArtworkButton("Cancel","homeArtCancel");
        apply.Click+=delegate{try{Save(root,crop.Draft);sheet.DialogResult=DialogResult.OK;sheet.Close();}
            catch(IOException ex){MessageBox.Show(sheet,ex.Message,"Home artwork");}catch(UnauthorizedAccessException ex){MessageBox.Show(sheet,ex.Message,"Home artwork");}};
        cancel.Click+=delegate{sheet.Close();};
        sheet.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Escape&&!choices.DroppedDown){e.Handled=true;sheet.Close();}};
        actions.Controls.AddRange(new Control[]{apply,cancel});layout.Controls.Add(actions,0,4);
        return sheet;
    }

    internal static async Task Edit(Launcher owner,string root){
        using(var sheet=Editor(root,owner.Font,owner.BannerSize))await owner.ArtworkSheet(sheet);
    }
}

sealed partial class Launcher {
    internal Task<DialogResult> ArtworkSheet(Form sheet){return Inline(sheet);}
    protected override int ArtworkTop {get{return pages==null?0:Math.Max(0,Math.Min(ClientSize.Height-1,pages.Top));}}
    internal Size BannerSize {get{return new Size(ClientSize.Width,Math.Max(1,ClientSize.Height-ArtworkTop));}}
}
