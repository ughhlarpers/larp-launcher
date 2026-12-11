using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Windows.Forms;

static class LauncherAppearanceTests {
    const BindingFlags Instance=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    const BindingFlags Static=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    static readonly Color Ocean=Color.FromArgb(91,169,255);
    static readonly string root=AppDomain.CurrentDomain.BaseDirectory;
    static readonly string prefs=Path.Combine(root,"profile","appearance.json");
    static void Assert(bool yes,string message){if(!yes)throw new InvalidOperationException(message);}
    static T Find<T>(Control owner,string id) where T:Control{
        var control=owner.Controls.Find(id,true).SingleOrDefault() as T;
        Assert(control!=null && control.Visible,"Missing visible control "+id);
        return control;
    }
    static void Push(Control owner,string id){Find<Button>(owner,id).PerformClick();Application.DoEvents();}
    static void Fits(Control owner,Control child){
        var area=owner.RectangleToScreen(owner.ClientRectangle);
        var bounds=child.RectangleToScreen(child.ClientRectangle);
        Assert(area.Contains(bounds) && bounds.Width>15 && bounds.Height>15,"Clipped accent dialog control "+child.Name);
    }
    static void Picker(Form form,Action<Form> exercise){
        Exception error=null;bool ran=false;var clock=Stopwatch.StartNew();
        using(var timer=new Timer{Interval=40}){
            timer.Tick+=delegate{
                var dialog=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f!=form && f.Name=="accentPicker");
                if(dialog==null){
                    if(clock.ElapsedMilliseconds>3500){timer.Stop();error=new IOException("Accent picker did not open");}
                    return;
                }
                timer.Stop();
                try{ran=true;exercise(dialog);}catch(Exception ex){error=ex;dialog.Close();}
            };
            timer.Start();Push(form,"settingsAccent");
        }
        if(error!=null)throw error;
        Assert(ran,"Appearance card did not open the accent picker");
    }
    static Color Accent(Type helper){return (Color)helper.GetProperty("Current",Static).GetValue(null,null);}
    static void SaveColor(Form dialog,string swatch,bool changeGame){
        foreach(string id in new[]{"accentAmber","accentOcean","accentMint","accentLavender","accentRose","accentLime","accentCustom","saveAccent","cancelAccent"})Fits(dialog,Find<Button>(dialog,id));
        Push(dialog,swatch);Find<CheckBox>(dialog,"accentMatchGameBadge").Checked=changeGame;
        Push(dialog,"saveAccent");
        Assert(dialog.DialogResult==DialogResult.OK,"Apply did not save appearance");
    }
    static bool ContainsColor(Bitmap image,Color selected){
        for(int y=0;y<image.Height;y++)for(int x=0;x<image.Width;x++){
            var c=image.GetPixel(x,y);
            if(c.A==255 && Math.Abs(c.R-selected.R)<4 && Math.Abs(c.G-selected.G)<4 && Math.Abs(c.B-selected.B)<4)return true;
        }
        return false;
    }
    static void VerifyBitmap(Type helper,Assembly app,Color original){
        var badge=helper.GetMethod("Badge",Static);
        using(var stream=app.GetManifestResourceStream("larp-badge.png"))
        using(var raw=new Bitmap(stream))
        using(var amber=(Bitmap)badge.Invoke(null,new object[]{original}))
        using(var recolored=(Bitmap)badge.Invoke(null,new object[]{Ocean})){
            int changed=0, black=0, white=0;
            Assert(amber.Size==raw.Size && recolored.Size==raw.Size,"Badge dimensions changed");
            for(int y=0;y<raw.Height;y++)for(int x=0;x<raw.Width;x++){
                Color a=raw.GetPixel(x,y),b=recolored.GetPixel(x,y);
                Assert(amber.GetPixel(x,y).ToArgb()==a.ToArgb(),"Default badge changed");
                Assert(a.A==b.A,"Recolor removed transparency");
                if(a.R==a.G && a.G==a.B)Assert(a.ToArgb()==b.ToArgb(),"Recolor modified the logo ink or star");
                if(a.A==255 && a.R==0 && a.G==0 && a.B==0)black++;
                if(a.A==255 && a.R>=246 && a.G>=246 && a.B>=246){Assert(a.ToArgb()==b.ToArgb(),"Recolor changed the white star");white++;}
                if(a.ToArgb()!=b.ToArgb())changed++;
            }
            Assert(black>100 && white>100 && changed>1000 && ContainsColor(recolored,Ocean),"Expected gold recolor with retained black/white logo pixels");
        }
    }
    [STAThread] static int Main(string[] args){
        try{
            Assert(args.Length==1 && File.Exists(Path.Combine(root,"appearance-fixture.txt")),"Use isolated fixture");
            WebRequest.DefaultWebProxy=new WebProxy("http://127.0.0.1:1");
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            var app=Assembly.LoadFrom(Path.Combine(root,"LarpLauncher.exe"));
            var helper=app.GetType("LauncherAppearance",true);
            var style=app.GetType("LauncherStyle",true);
            var original=(Color)helper.GetField("Default",Static).GetValue(null);
            var type=app.GetType("Launcher",true);
            bool restart=args[0]=="restart";
            bool disabled=args[0]=="disabled";
            Assert(Accent(helper).ToArgb()==(restart?Ocean:original).ToArgb(),"Startup color did not match profile");
            VerifyBitmap(helper,app,original);
            Assert(!(bool)helper.GetMethod("Allowed",Static).Invoke(null,new object[]{Color.Black}),"Low contrast accepted");
            using(var form=(Form)Activator.CreateInstance(type,true)){
                form.Opacity=0;form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-23000,-23000);
                form.Show();Application.DoEvents();
                Push(form,"navSettings");Push(form,"settingsAppearance");
                var header=(PictureBox)type.GetField("headerBadge",Instance).GetValue(form);
                if(disabled){
                    Picker(form,dialog=>{
                        Assert(!Find<CheckBox>(dialog,"accentMatchGameBadge").Checked,"An explicit opt-out was lost on restart");
                        Push(dialog,"cancelAccent");
                    });
                    Assert(Accent(helper).ToArgb()==original.ToArgb(),"Opt-out profile lost original amber");
                }else if(!restart){
                    Picker(form,dialog=>{
                        Assert(Find<CheckBox>(dialog,"accentMatchGameBadge").Checked,"New profiles should match the badge until opted out");
                        Push(dialog,"accentMint");
                        var value=Find<Label>(dialog,"accentPreviewValue").Text;
                        Assert(value.Contains("Mint"),"Swatch didn't update preview");
                        Push(dialog,"cancelAccent");
                    });
                    Assert(!File.Exists(prefs) && Accent(helper).ToArgb()==original.ToArgb(),"Cancel changed active theme or wrote preferences");
                    Picker(form,dialog=>SaveColor(dialog,"accentOcean",true));
                    Assert(Accent(helper).ToArgb()==Ocean.ToArgb() && ContainsColor((Bitmap)header.Image,Ocean),"Saved accent did not update live launcher badge");
                    using(var caption=form.Icon.ToBitmap())Assert(ContainsColor(caption,Ocean),"Native title icon did not update");
                    Assert(Find<Button>(form,"navSettings").FlatAppearance.BorderColor.ToArgb()==Ocean.ToArgb(),"Selected navigation did not preserve its state through repaint");
                    Color ink=(Color)style.GetField("Text",Static).GetValue(null);
                    foreach(var state in new[]{"Primary","PrimaryHover","PrimaryPressed"}){
                        var fill=(Color)style.GetProperty(state,Static).GetValue(null,null);
                        var contrast=(double)helper.GetMethod("Contrast",Static).Invoke(null,new object[]{ink,fill});
                        Assert(contrast>=4.5,"Primary contrast "+state+" "+contrast);
                    }
                    Assert(File.ReadAllText(prefs).Contains("\"MatchGameBadge\":true"),"Game opt-in was not persisted");
                }else{
                    Assert(ContainsColor((Bitmap)header.Image,Ocean),"Restart did not restore the badge");
                    Picker(form,dialog=>{
                        Assert(Find<CheckBox>(dialog,"accentMatchGameBadge").Checked,"Restart did not restore game choice");
                        SaveColor(dialog,"accentAmber",false);
                    });
                    Assert(Accent(helper).ToArgb()==original.ToArgb() && File.ReadAllText(prefs).Contains("\"MatchGameBadge\":false"),"Amber and game opt-out did not reset");
                }
                form.Close();Application.DoEvents();
            }
            Console.WriteLine("PASS appearance "+args[0]+": safe default, golden-pixel recolor, native launcher badge, Settings layout, contrast, cancel/save and restart.");
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
