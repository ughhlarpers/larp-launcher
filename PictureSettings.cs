using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

static class PictureSettings {
    internal static string[] Choices(string list) {
        var result=new List<string>();
        foreach(string item in list.Split(',').Select(s=>s.Trim())){
            var range=Regex.Match(item,@"^(\d+) to (\d+)$");
            if(range.Success){
                int lo=int.Parse(range.Groups[1].Value),hi=int.Parse(range.Groups[2].Value);
                for(int i=lo;i<=hi;i++)result.Add(i.ToString());
            }else result.Add(item);
        }
        return result.ToArray();
    }
    internal static void ResetResolution(string path) {
        if(!File.Exists(path))return;
        string original=File.ReadAllText(path);
        // Older settings files can have unsectioned keys. Leave other sections alone.
        string section="";
        string updated=Regex.Replace(original,@"[^\r\n]+(?:\r\n|\r|\n|$)",delegate(Match line){
            var header=Regex.Match(line.Value,@"^\s*\[([^\]]+)\]");
            if(header.Success)section=header.Groups[1].Value.Trim();
            if((section=="" || section.Equals("picture",StringComparison.OrdinalIgnoreCase)) &&
               Regex.IsMatch(line.Value,@"^\s*resolution\s*=",RegexOptions.IgnoreCase))return "";
            return line.Value;
        });
        if(updated==original)return;
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(temp,updated,new UTF8Encoding(false));
            if(File.ReadAllText(path)!=original)throw new IOException("game settings changed during reset. try again after closing the game.");
            File.Replace(temp,path,null);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal static void Save(string path,string original,Dictionary<string,string> changes,Dictionary<string,string> pages) {
        if(changes.Count==0)return;
        string current=File.Exists(path)?File.ReadAllText(path):null;
        if(original!=current)throw new IOException("the game settings changed. reopen this editor to load the latest values.");
        string newline=current!=null && current.Contains("\r\n")?"\r\n":"\n";
        var lines=(current??"").Replace("\r\n","\n").Split('\n').ToList();
        foreach(var kv in changes){
            var key=new Regex(@"^\s*"+Regex.Escape(kv.Key)+@"\s*=",RegexOptions.IgnoreCase);
            int index=lines.FindLastIndex(s=>key.IsMatch(s));
            if(index>=0){
                string old=lines[index];int comment=old.IndexOfAny(new[]{';','#'});
                lines[index]=old.Substring(0,old.IndexOf('=')+1)+" "+kv.Value+(comment<0?"":" "+old.Substring(comment));
            }else{
                string section="["+pages[kv.Key]+"]";
                int head=lines.FindIndex(s=>s.Trim().Equals(section,StringComparison.OrdinalIgnoreCase));
                if(head<0){lines.Add(section);head=lines.Count-1;}
                lines.Insert(head+1,kv.Key+" = "+kv.Value);
            }
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(temp,String.Join(newline,lines),new UTF8Encoding(false));
            if(original==null)File.Move(temp,path);else File.Replace(temp,path,null);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    public static void Edit(Form owner,string path,bool knownRuntime,Func<string,string> environment){
        string original=File.Exists(path)?File.ReadAllText(path):null;
        var current=InputBindings.Read((original??"").Split('\n'));
        var initial=new Dictionary<string,string>();
        var pages=new Dictionary<string,string>();
        var cells=new Dictionary<string,DataGridViewCell>();
        using(var form=new LauncherWindow{Text="game settings",Font=owner.Font,BackColor=Color.Black,ForeColor=Color.White,ClientSize=new Size(720,520),StartPosition=FormStartPosition.CenterParent})
        using(var catalog=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Picture.tsv"))){
            var tabs=new TabControl{Dock=DockStyle.Fill};
            var grids=new Dictionary<string,DataGridView>();
            string line;
            while((line=catalog.ReadLine())!=null){
                string[] s=line.Split('\t');string page=s[0],key=s[1],value;
                if(!current.TryGetValue(key,out value)){if(!knownRuntime)continue;value="default";}
                DataGridView grid;
                if(!grids.TryGetValue(page,out grid)){
                    var tab=new TabPage(page);tabs.TabPages.Add(tab);
                    grid=new DataGridView{Dock=DockStyle.Fill,BackgroundColor=Color.Black,RowHeadersVisible=false,AllowUserToAddRows=false,AllowUserToDeleteRows=false,EditMode=DataGridViewEditMode.EditOnEnter,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
                    grid.DefaultCellStyle.BackColor=Color.FromArgb(30,30,30);grid.DefaultCellStyle.ForeColor=Color.White;
                    grid.Columns.Add("option","option");grid.Columns.Add("saved","saved value");grid.Columns.Add("override","launch override");
                    foreach(DataGridViewColumn col in grid.Columns)col.SortMode=DataGridViewColumnSortMode.NotSortable;
                    grid.Columns[0].ReadOnly=grid.Columns[2].ReadOnly=true;tab.Controls.Add(grid);grids[page]=grid;
                }
                string env=s.Length>4 && s[4].Length>0?environment(s[4]):null;
                int n=grid.Rows.Add(s[2].ToLowerInvariant(),null,env);
                var cell=new DataGridViewComboBoxCell{FlatStyle=FlatStyle.Flat};
                cell.Items.AddRange(Choices(s[3]));if(!cell.Items.Contains(value))cell.Items.Add(value);
                grid.Rows[n].Cells[1]=cell;cell.Value=value;
                initial[key]=value;pages[key]=page;cells[key]=cell;
            }
            if(cells.Count==0)throw new IOException("launch this title once with a runtime that supports the F10 settings menu.");
            Action updateArtwork=()=>{if(tabs.SelectedTab!=null)form.SelectArtwork("game settings/"+tabs.SelectedTab.Text);};
            tabs.SelectedIndexChanged+=delegate{updateArtwork();};
            updateArtwork();
            var hint=new Label{Text="saved values apply on the next game launch. use F10 for live changes.\nlaunch overrides take priority. choose “game setting” under resolution to use the saved size.",Dock=DockStyle.Top,Height=48};
            var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true};
            var save=new LauncherButton{Text="save",FlatStyle=FlatStyle.Flat};
            var cancel=new LauncherButton{Text="cancel",FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.Cancel};
            save.Click+=delegate{try{
                foreach(var grid in grids.Values)grid.EndEdit();
                var changes=cells.Where(p=>initial[p.Key]!=(string)p.Value.Value).ToDictionary(p=>p.Key,p=>(string)p.Value.Value);
                Save(path,original,changes,pages);form.DialogResult=DialogResult.OK;
            }catch(Exception ex){MessageBox.Show(form,ex.Message,"game settings");}};
            bar.Controls.Add(save);bar.Controls.Add(cancel);form.Controls.Add(tabs);form.Controls.Add(hint);form.Controls.Add(bar);
            foreach(var grid in grids.Values)LauncherStyle.PageGrid(grid);
            form.ShowDialog(owner);
        }
    }
}
