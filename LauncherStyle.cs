using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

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
            g.TranslateTransform(0,1.5f);
            using(var shadow=new Pen(Color.FromArgb(55,0,0,0),2.5f))g.DrawPath(shadow,shape);
            g.TranslateTransform(0,-1.5f);
            var top=Color.FromArgb(hover?196:181,down?0:10,down?0:10,down?0:10);
            var bottom=Color.FromArgb(hover?224:212,3,3,3);
            if(control.Name=="primaryLaunch"){top=Color.FromArgb(245,hover?65:53,hover?65:53,hover?65:53);bottom=Color.FromArgb(245,20,20,20);}
            using(var fill=new System.Drawing.Drawing2D.LinearGradientBrush(control.ClientRectangle,top,bottom,90f))
                g.FillPath(fill,shape);
            using(var stroke=new Pen(edge,1f))g.DrawPath(stroke,shape);
        }
        g.Restore(state);
    }
}

class LauncherButton : Button {
    bool pressed;
    internal bool NavigationItem;
    public LauncherButton(){Cursor=Cursors.Hand;DoubleBuffered=true;}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);pressed=e.Button==MouseButtons.Left;Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e){pressed=false;base.OnMouseUp(e);Invalidate();}
    protected override void OnMouseCaptureChanged(EventArgs e){pressed=false;base.OnMouseCaptureChanged(e);Invalidate();}
    protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);if(e.KeyCode==Keys.Space){pressed=true;Invalidate();}}
    protected override void OnKeyUp(KeyEventArgs e){pressed=false;base.OnKeyUp(e);Invalidate();}
    protected void PaintButtonSurface(Graphics g){
        bool over=Enabled && ClientRectangle.Contains(PointToClient(Cursor.Position));
        Color edge=Color.FromArgb(85,154,154,154);
        if(Enabled && FlatAppearance.BorderColor==LauncherStyle.Accent)edge=Color.FromArgb(175,LauncherStyle.Accent);
        if(Focused && ShowFocusCues)edge=LauncherStyle.Accent;
        else if(over)edge=Color.FromArgb(165,LauncherStyle.Muted);
        ControlShape.PaintSurface(g,this,edge,over,pressed);
    }
    protected override void OnPaint(PaintEventArgs e){
        if(Width<5 || Height<5)return;
        if(NavigationItem){
            bool selected=FlatAppearance.BorderColor==LauncherStyle.Accent;
            e.Graphics.Clear(Color.FromArgb(19,19,19));
            var navFlags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,selected?Color.White:LauncherStyle.Muted,navFlags);
            if(selected)using(var line=new Pen(Color.Gainsboro,2))e.Graphics.DrawLine(line,Width/2-9,Height-5,Width/2+9,Height-5);
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-2,-2),Color.White,Color.Black);
            return;
        }
        PaintButtonSurface(e.Graphics);
        var bounds=Rectangle.Inflate(ClientRectangle,-6,-2);
        if(Image!=null){
            int gap=String.IsNullOrEmpty(Text)?0:4;
            int textWidth=TextRenderer.MeasureText(Text,Font).Width;
            int x=bounds.Left+Math.Max(0,(bounds.Width-Image.Width-gap-textWidth)/2);
            e.Graphics.DrawImage(Image,x,(Height-Image.Height)/2,Image.Width,Image.Height);
            int start=x+Image.Width+gap;
            bounds=new Rectangle(start,bounds.Top,Math.Min(textWidth,Math.Max(0,bounds.Right-start)),bounds.Height);
        }
        var flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis;
        if(!UseMnemonic)flags|=TextFormatFlags.NoPrefix;
        else if(!ShowKeyboardCues)flags|=TextFormatFlags.HidePrefix;
        TextRenderer.DrawText(e.Graphics,Text,Font,bounds,Enabled?ForeColor:LauncherStyle.Muted,flags);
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
    internal static readonly Color Surface = Color.FromArgb(9,9,9);
    internal static readonly Color Field = Color.FromArgb(9,9,9);
    internal static readonly Color Hover = Color.FromArgb(33,33,33);
    internal static readonly Color Edge = Color.FromArgb(83,83,83);
    internal static readonly Color Accent = Color.FromArgb(214,214,214);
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
