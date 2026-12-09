using System;
using System.Globalization;
using System.Collections.Generic;
using System.IO;

static class PlayerLabels {
    static readonly Dictionary<string,string> labels=Load();
    static Dictionary<string,string> Load(){
        var rows=new Dictionary<string,string>();
        using(var r=new StreamReader(typeof(PlayerLabels).Assembly.GetManifestResourceStream("PlayerLabels.tsv"))){
            int col=Array.IndexOf(r.ReadLine().Split('|'),CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
            if(col<=0)return rows;
            string line;while((line=r.ReadLine())!=null){
                var fields=line.Split('|');if(fields.Length>col)rows.Add(fields[0],fields[col]);
            }
        }
        return rows;
    }
    internal static string Get(string english){string text;return labels.TryGetValue(english,out text)?text:english;}
}
