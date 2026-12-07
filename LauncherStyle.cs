using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

static class LauncherStyle {
    [DllImport("gdi32.dll",CharSet=CharSet.Unicode)]
    static extern int AddFontResourceEx(string path,uint flags,IntPtr reserved);
    static readonly string assets=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets");
    static LauncherStyle(){AddFontResourceEx(Path.Combine(assets,"Lato-Regular.ttf"),16,IntPtr.Zero);}
    public static Font Font(float size){return new Font("Lato",size);}
    public static void Icon(Button button,string name, bool light, Color? tint=null){
        string file=Path.Combine(assets,name+".png");
        if(!File.Exists(file))return;
        using(var source=new Bitmap(file)){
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
        var prev=new Button{Text="previous",FlatStyle=FlatStyle.Flat};
        var next=new Button{Text="next",FlatStyle=FlatStyle.Flat};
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
    async Task<DialogResult> Inline(Form sheet){
        Control previous=Controls.Cast<Control>().First(c=>c.Visible);
        var done=new TaskCompletionSource<DialogResult>();
        var oldAccept=AcceptButton;var oldCancel=CancelButton;AcceptButton=null;CancelButton=null;
        sheet.TopLevel=false;sheet.FormBorderStyle=FormBorderStyle.None;sheet.Dock=DockStyle.Fill;
        var header=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true};
        var back=Btn("← back");back.Click+=delegate{sheet.Close();};
        header.Controls.Add(back);header.Controls.Add(new Label{Text=sheet.Text,AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(12,0,0,0)});
        var body=sheet.Controls[0];
        var frame=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty};
        frame.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        frame.RowStyles.Add(new RowStyle(SizeType.AutoSize));frame.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        sheet.Controls.Add(frame);frame.Controls.Add(header,0,0);frame.Controls.Add(body,0,1);
        sheet.Padding=new Padding(18,10,18,12);
        sheet.FormClosed+=delegate{var result=sheet.DialogResult;if(!IsDisposed && IsHandleCreated)BeginInvoke(new Action(()=>done.TrySetResult(result)));else done.TrySetResult(result);};
        previous.Visible=false;Controls.Add(sheet);sheet.BringToFront();sheet.Show();back.Focus();
        try{return await done.Task;}
        finally{Controls.Remove(sheet);previous.Visible=true;previous.BringToFront();AcceptButton=oldAccept;CancelButton=oldCancel;}
    }
}
