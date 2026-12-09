using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

sealed partial class Launcher {
    readonly Label savePlayerName=new Label{AutoSize=true};
    readonly PictureBox playerPicture=new PictureBox{Size=new Size(64,64),SizeMode=PictureBoxSizeMode.Zoom};
    readonly ComboBox playerList=List(false);
    string playerId="";
    string PlayersFolder {get{return Path.Combine(root,"profile","players");}}
    string PlayerFolder(string id){
        Guid key;
        if(!Guid.TryParseExact(id,"N",out key))throw new IOException("unknown player");
        return Path.Combine(PlayersFolder,key.ToString("N"));
    }
    string ActiveDataRoot(){
        return playerId.Length==0?Support.DataRoot(overrides):Path.Combine(PlayerFolder(playerId),"data");
    }
    sealed class PlayerEntry {
        public string Id,Name;
        public override string ToString(){return Name;}
    }
    string PlayerName(string id){
        string path=Path.Combine(id==""?PlayersFolder:PlayerFolder(id),id==""?"original-name.txt":"name.txt");
        return File.Exists(path)?File.ReadAllText(path):(id==""?PlayerLabels.Get("original player"):"player");
    }
    string PictureFile(){return Path.Combine(playerId==""?PlayersFolder:PlayerFolder(playerId),playerId==""?"original.png":"picture.png");}
    void RefreshPlayers(){
        savePlayerName.Text=PlayerName(playerId);
        var old=playerPicture.Image;playerPicture.Image=null;if(old!=null)old.Dispose();
        if(File.Exists(PictureFile()))try{using(var img=Image.FromFile(PictureFile()))playerPicture.Image=new Bitmap(img);}catch(ArgumentException){}catch(IOException){}
        playerList.Items.Clear();
        playerList.Items.Add(new PlayerEntry{Id="",Name=PlayerName("")});
        if(Directory.Exists(PlayersFolder))foreach(string dir in Directory.GetDirectories(PlayersFolder).OrderBy(s=>s)){
            string id=Path.GetFileName(dir);Guid guid;
            if(Guid.TryParseExact(id,"N",out guid))playerList.Items.Add(new PlayerEntry{Id=id,Name=PlayerName(id)});
        }
        playerList.SelectedIndex=playerList.Items.Cast<PlayerEntry>().ToList().FindIndex(p=>p.Id==playerId);
    }
    string AskPlayerName(string old){
        using(var form=new LauncherWindow{Text=PlayerLabels.Get("player name"),ClientSize=new Size(350,105),StartPosition=FormStartPosition.CenterParent}){
            var box=new TextBox{Text=old,MaxLength=40,Width=318,Location=new Point(16,16)};
            var save=Btn(PlayerLabels.Get("save"));save.Location=new Point(16,55);save.DialogResult=DialogResult.OK;
            form.Controls.AddRange(new Control[]{box,save});form.AcceptButton=save;
            if(form.ShowDialog(this)!=DialogResult.OK)return null;
            string name=box.Text.Trim();if(name.Length==0)throw new IOException(PlayerLabels.Get("enter a player name"));
            return name;
        }
    }
    void ChangePlayer(Action action){
        try{
            if(busy || Storage.AnyRuntime() || (packageWindow!=null && !packageWindow.HasExited))
                throw new IOException("close the game before changing players");
            action();
        }catch(Exception ex){status.Text=ex.Message;}
        RefreshPlayers();
    }
    void UsePlayer(string id){
        string old=playerId;playerId=id;
        try{SaveProfile();}catch{playerId=old;throw;}
        lastCrash=null;details.Visible=false;UpdatePlaySummary();
        status.Text="active player · "+PlayerName(id);
    }
    void PlayerControls(){
        var add=Btn(PlayerLabels.Get("new player"));var rename=Btn(PlayerLabels.Get("rename"));var archive=Btn(PlayerLabels.Get("archive"));
        Row(PlayerLabels.Get("active player"),playerList,add);Actions(PlayerLabels.Get("manage player"),rename,archive);
        var portrait=Btn(PlayerLabels.Get("choose picture"));Row(PlayerLabels.Get("picture"),playerPicture,portrait);
        portrait.Click+=delegate{ChangePlayer(()=>{
            using(var picker=new OpenFileDialog{Filter="pictures|*.jpg;*.jpeg;*.png;*.bmp"}){
                if(picker.ShowDialog(this)!=DialogResult.OK)return;
                using(var src=Image.FromFile(picker.FileName))using(var thumb=new Bitmap(96,96)){
                    using(var g=Graphics.FromImage(thumb)){
                        int side=Math.Min(src.Width,src.Height);
                        g.DrawImage(src,new Rectangle(0,0,96,96),new Rectangle((src.Width-side)/2,(src.Height-side)/2,side,side),GraphicsUnit.Pixel);
                    }
                    string path=PictureFile();Directory.CreateDirectory(Path.GetDirectoryName(path));
                    string tmp=path+"."+Guid.NewGuid().ToString("N");
                    try{thumb.Save(tmp,System.Drawing.Imaging.ImageFormat.Png);if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);}
                    finally{if(File.Exists(tmp))File.Delete(tmp);}
                }
            }
        });};
        var restore=Btn(PlayerLabels.Get("restore archived player"));Actions(PlayerLabels.Get("backups"),restore);
        restore.Click+=delegate{ChangePlayer(()=>{
            string back=Path.Combine(PlayersFolder,"backups");
            if(!Directory.Exists(back))throw new IOException(PlayerLabels.Get("no archived players"));
            using(var dialog=new LauncherWindow{Text=PlayerLabels.Get("restore player"),ClientSize=new Size(360,100),StartPosition=FormStartPosition.CenterParent}){
                var list=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=320,Location=new Point(12,12)};
                foreach(string dir in Directory.GetDirectories(back)){
                    Guid key;string id=Path.GetFileName(dir);
                    if(Guid.TryParseExact(id,"N",out key) && File.Exists(Path.Combine(dir,"name.txt")))list.Items.Add(new PlayerEntry{Id=id,Name=File.ReadAllText(Path.Combine(dir,"name.txt"))});
                }
                if(list.Items.Count==0)throw new IOException(PlayerLabels.Get("no archived players"));
                list.SelectedIndex=0;var ok=Btn(PlayerLabels.Get("restore"));ok.DialogResult=DialogResult.OK;ok.Location=new Point(12,50);dialog.AcceptButton=ok;
                dialog.Controls.AddRange(new Control[]{list,ok});if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                var item=(PlayerEntry)list.SelectedItem;Directory.Move(Path.Combine(back,item.Id),PlayerFolder(item.Id));UsePlayer(item.Id);
            }
        });};
        Describe(playerList,"Managed launches, game settings and save tools use this player. Builds and shader caches are shared.");
        playerList.SelectionChangeCommitted+=delegate{var p=(PlayerEntry)playerList.SelectedItem;if(p!=null)ChangePlayer(()=>UsePlayer(p.Id));};
        add.Click+=delegate{ChangePlayer(()=>{
            string name=AskPlayerName("");if(name==null)return;
            string id=Guid.NewGuid().ToString("N"),dir=PlayerFolder(id);
            Directory.CreateDirectory(Path.Combine(dir,"data"));File.WriteAllText(Path.Combine(dir,"name.txt"),name);UsePlayer(id);
        });};
        rename.Click+=delegate{ChangePlayer(()=>{
            string name=AskPlayerName(PlayerName(playerId));if(name==null)return;
            string dir=playerId==""?PlayersFolder:PlayerFolder(playerId);Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir,playerId==""?"original-name.txt":"name.txt"),name);
        });};
        archive.Click+=delegate{ChangePlayer(()=>{
            if(playerId=="")throw new IOException("the original player keeps your existing game folder and saves");
            if(MessageBox.Show(this,"Archive "+PlayerName(playerId)+" with all their saves and switch to the original player?","archive player",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            string old=playerId,dir=PlayerFolder(old),back=Path.Combine(PlayersFolder,"backups");
            Directory.CreateDirectory(back);UsePlayer("");
            string dest=Path.Combine(back,old);try{Directory.Move(dir,dest);}catch{UsePlayer(old);throw;}
            status.Text="player and saves archived in "+dest;
        });};
    }
}
