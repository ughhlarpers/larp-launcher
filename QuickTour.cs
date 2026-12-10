using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

sealed partial class Launcher {
    readonly TableLayoutPanel quickTourBar=new TableLayoutPanel {
        Name="quickTourBar", AccessibleName="Quick tour", Dock=DockStyle.Fill, AutoSize=true,
        ColumnCount=2, RowCount=1, Margin=Padding.Empty, Padding=new Padding(20,5,16,5),
        BackColor=Color.FromArgb(25,25,25), Visible=false
    };
    readonly Label tourTip=new Label {
        Name="tourTip", AutoSize=true, Anchor=AnchorStyles.Left, Margin=new Padding(0,2,8,2),
        MaximumSize=new Size(340,0), UseMnemonic=false
    };
    readonly Button tourStart=Btn("Quick tour"),tourBack=Btn("Back"),tourNext=Btn("Next"),tourSkip=Btn("Skip");
    bool tourActive,tourDismissed,returningProfile;
    Control tourOrigin;
    string TourMarker { get { return Path.Combine(Path.GetDirectoryName(profile),"quick-tour-v1.seen"); } }

    void SetupQuickTour(){
        returningProfile=File.Exists(profile);
        tourDismissed=File.Exists(TourMarker);
        quickTourBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        quickTourBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        quickTourBar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var actions=new FlowLayoutPanel{Anchor=AnchorStyles.Right,AutoSize=true,WrapContents=false,Margin=Padding.Empty};
        foreach(var b in new[]{tourStart,tourBack,tourNext,tourSkip}){
            b.Margin=new Padding(2,0,2,0);actions.Controls.Add(b);
        }
        tourStart.Name="tourStart";tourBack.Name="tourBack";tourNext.Name="tourNext";tourSkip.Name="tourSkip";
        quickTourBar.Controls.Add(tourTip,0,0);quickTourBar.Controls.Add(actions,1,0);
        quickTourBar.Layout+=delegate{
            int width=Math.Max(72,quickTourBar.DisplayRectangle.Width-actions.PreferredSize.Width-tourTip.Margin.Horizontal);
            if(tourTip.MaximumSize.Width!=width)tourTip.MaximumSize=new Size(width,0);
        };
        tourStart.Click+=delegate{StartQuickTour();};
        tourBack.Click+=delegate{GoToTourPage(activePage==settingsHost?buildsHost:home);};
        tourNext.Click+=delegate{
            if(activePage==settingsHost)EndQuickTour();
            else GoToTourPage(activePage==home?buildsHost:settingsHost);
        };
        tourSkip.Click+=delegate{EndQuickTour();};
        homeTab.EnabledChanged+=delegate{UpdateTourVisibility();};
    }

    void StartQuickTour(){
        if(tourActive)return;
        tourOrigin=activePage;tourActive=true;
        GoToTourPage(home);
    }
    void GoToTourPage(Control page){
        if(page==buildsHost)buildSection(InstalledPage);
        Page(page);
        if(tourNext.CanFocus)tourNext.Focus();
    }
    void EndQuickTour(){
        Control origin=tourOrigin;
        tourOrigin=null;tourActive=false;tourDismissed=true;
        if(origin!=null)Page(origin);else UpdateTourVisibility();
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(TourMarker));
            using(File.Open(TourMarker,FileMode.OpenOrCreate,FileAccess.Write,FileShare.ReadWrite)){}
        }catch(IOException){status.Text="Tour closed for this session. The launcher couldn’t save that preference.";}
        catch(UnauthorizedAccessException){status.Text="Tour closed for this session. The launcher couldn’t save that preference.";}
        if(activePage==home && play.CanFocus)play.Focus();
        else if(activePage==settingsHost && settingsTab.CanFocus)settingsTab.Focus();
    }
    void UpdateTourVisibility(){
        bool tourPage=activePage==home || activePage==buildsHost || activePage==settingsHost;
        quickTourBar.Visible=homeTab.Enabled && tourPage &&
            (tourActive || (activePage==home && !tourDismissed && activeHomeSession==null));
    }
    void UpdateTourPage(){
        tourStart.Visible=!tourActive;tourBack.Visible=tourActive && activePage!=home;tourNext.Visible=tourActive;
        tourSkip.Visible=!tourActive || activePage!=settingsHost;
        tourStart.Text="Quick tour";tourBack.Text="Back";tourNext.Text=activePage==settingsHost?"Done":"Next";tourSkip.Text="Skip";
        if(!tourActive)tourTip.Text=returningProfile?"Welcome back. Take a quick tour of the new layout.":
            "New here? Take a quick tour or choose Set up game to start.";
        else if(activePage==home)tourTip.Text="1 of 3 · Home\nChoose a preset below. Edit it to save a build, mods and resolution. During play, come back here to close the game.";
        else if(activePage==buildsHost)tourTip.Text="2 of 3 · Library\nManage builds here. Under Mods, choose an installed build and add a trainer menu or compatible add-ons.";
        else if(activePage==settingsHost)tourTip.Text="3 of 3 · Settings\nChoose Change artwork to use your own screenshot, or Manage activity to share gameplay on Discord.";
        UpdateTourVisibility();
    }
}
