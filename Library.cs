using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

static class Library {
    public static string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PhotoPair","Fonts");
    public static readonly Dictionary<string,string> Names=new Dictionary<string,string>();
    public static string Register(string path){
        var face=new GlyphTypeface(new Uri(path));
        var local=System.Globalization.CultureInfo.GetCultureInfo("zh-CN");
        string family;
        if(!face.FamilyNames.TryGetValue(local,out family))family=face.FamilyNames.Values.First();
        string label="导入 · "+family+" · "+Path.GetFileNameWithoutExtension(path).Substring(0,6);
        string uri=new Uri(path).AbsoluteUri+"#"+family;
        GlyphTypeface check;
        if(!new Typeface(new FontFamily(uri),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal).TryGetGlyphTypeface(out check)||
            !string.Equals(check.FontUri.LocalPath,path,StringComparison.OrdinalIgnoreCase))throw new Exception("无法加载该字体");
        Names[label]=uri;
        return label;
    }
    public static void Load(){
        if(!Directory.Exists(Folder))return;
        foreach(string f in Directory.GetFiles(Folder)){
            try{Register(f);}catch{}
        }
    }
    public static string Import(string path){
        string ext=Path.GetExtension(path).ToLowerInvariant();
        if(ext!=".ttf"&&ext!=".otf")throw new Exception("请选择 TTF 或 OTF 文件");
        new GlyphTypeface(new Uri(path));
        Directory.CreateDirectory(Folder);
        string id;
        using(var h=System.Security.Cryptography.SHA256.Create())
        using(var file=File.OpenRead(path))id=BitConverter.ToString(h.ComputeHash(file)).Replace("-","");
        string dest=Path.Combine(Folder,id+ext);
        if(!File.Exists(dest))File.Copy(path,dest);
        return Register(dest);
    }
}
partial class MainUI {
    void FontList(){
        Combo("FontList").ItemsSource=Library.Names.Keys.OrderBy(k=>k).Concat(Print.Hand).Concat(Fonts.SystemFontFamilies.Select(f=>f.Source).OrderBy(f=>f)).ToArray();
    }
    void ImportFonts(){
        var dlg=new Microsoft.Win32.OpenFileDialog{Multiselect=true,Filter="字体文件|*.ttf;*.otf"};
        if(dlg.ShowDialog(w)!=true)return;
        var errors=new List<string>();
        string selected=null;
        foreach(string path in dlg.FileNames){
            try{selected=Library.Import(path);}catch(Exception ex){errors.Add(Path.GetFileName(path)+"  "+ex.Message);}
        }
        if(selected!=null){FontList();Combo("FontList").SelectedItem=selected;Schedule();}
        if(errors.Count>0)MessageBox.Show(w,string.Join("\n",errors),"以下字体未能导入");
    }
}
