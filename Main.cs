using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Reflection;
using System.Xml.Serialization;
using System.Threading;
using Forms=System.Windows.Forms;

[assembly: AssemblyTitle("拾光双拼 · LumiPair")]
[assembly: AssemblyProduct("LumiPair")]
partial class MainUI {
    static readonly string[] papers={"#FFFFFF","#FFF6DF","#F5E8D7","#FCE4E7","#E1F1E7","#E0ECF8","#EFE6FA"};
    void Sides(){
        bool mirror=Check("Mirror").IsChecked==true;
        Label("SideA").Text=mirror?" 外侧":" 左";
        Label("SideB").Text=mirror?" 内侧":" 右";
        Schedule();
    }
    Window w;
    List<Photo> items=new List<Photo>();
    ListBox list;
    Image preview;
    Dictionary<Photo,Source> cache=new Dictionary<Photo,Source>();
    Settings s=new Settings();
    bool updating,busy,valid=true;
    DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(90)};
    T Get<T>(string name){return (T)w.FindName(name);}
    TextBox Field(string name){return Get<TextBox>(name);}
    ComboBox Combo(string name){return Get<ComboBox>(name);}
    TextBlock Label(string name){return Get<TextBlock>(name);}
    CheckBox Check(string name){return Get<CheckBox>(name);}
    void Click(string n,Action a){Get<Button>(n).Click+=(o,e)=>{try{a();}catch(Exception ex){MessageBox.Show(w,ex.Message);}};}
    Photo Active {get{return list.SelectedItem as Photo;}}
    int Page {get{return Math.Max(0,list.SelectedIndex/2);}}
    int Total {get{return (items.Count+1)/2;}}
    Photo[] Pair(int i){
        Photo a=items[i*2];
        return new[]{a,i*2+1<items.Count?items[i*2+1]:s.Repeat?a:null};
    }
    void Refresh(int index){
        list.Items.Refresh();
        list.SelectedIndex=Math.Min(items.Count-1,Math.Max(0,index));
        if(Active!=null)list.ScrollIntoView(Active);
        Select();
    }
    void CaptionMode(){
        var field=Field("Caption");
        bool multi=Active!=null&&Active.Multi;
        Check("Multi").IsChecked=multi;
        Check("Multi").IsEnabled=field.IsEnabled=Active!=null;
        field.AcceptsReturn=multi;
        field.TextWrapping=multi?TextWrapping.Wrap:TextWrapping.NoWrap;
        field.Height=multi?78:33;
        field.Text=Active==null?"":multi?Active.Caption:Active.Caption.Replace("\r\n"," ").Replace("\n"," ").Replace("\r"," ");
        Label("Hint").Text=multi?"回车换行，长句自动折行，过长会缩小":"仅当前照片，勾选多行可换行";
    }
    void Select(){
        updating=true;
        CaptionMode();
        Combo("Fit").SelectedIndex=Active!=null&&Active.Fill?1:0;
        updating=false;Schedule();
    }
    void Schedule(){
        if(updating||busy)return;
        timer.Stop();timer.Start();
    }
    void ShowSettings(Settings a){
        updating=true;
        s=a;
        Check("Mirror").IsChecked=s.Mirror;Sides();
        Field("Lift").Text=s.Lift.ToString();
        Combo("Paper").SelectedIndex=Array.FindIndex(papers,v=>v.Equals(s.Paper,StringComparison.OrdinalIgnoreCase));
        Field("L").Text=s.Left.ToString();Field("R").Text=s.Right.ToString();
        Field("T").Text=s.Top.ToString();Field("B").Text=s.Bottom.ToString();
        Field("Size").Text=s.Size.ToString();Combo("FontList").Text=s.Font;
        Combo("Line").SelectedIndex=s.Line;Combo("Weight").SelectedIndex=s.Weight;Combo("Ink").SelectedIndex=s.Ink;
        Get<StackPanel>("Marks").Visibility=s.Guide?Visibility.Visible:Visibility.Collapsed;
        Check("Guide").IsChecked=s.Guide;Check("Repeat").IsChecked=s.Repeat;
        Check("Date").IsChecked=s.Date;Combo("Format").SelectedIndex=s.Png?1:0;
        updating=false;Schedule();
    }
    double Number(string n,double min,double max){
        double v;
        if(!double.TryParse(Field(n).Text,out v)||!(v>=min&&v<=max))throw new Exception(n=="Size"?"字号范围 1–72 磅":"请填写有效的白边尺寸（毫米）");
        return v;
    }
    void Read(){
        s.Mirror=Check("Mirror").IsChecked==true;s.Lift=Number("Lift",0,30);
        s.Left=Number("L",0,73);s.Right=Number("R",0,73);
        s.Top=Number("T",0,99);s.Bottom=Number("B",0,99);
        s.Size=Number("Size",1,72);s.Font=Combo("FontList").Text;
        if(string.IsNullOrWhiteSpace(s.Font))s.Font="Microsoft YaHei UI";
        s.Line=Math.Max(0,Combo("Line").SelectedIndex);s.Weight=Math.Max(0,Combo("Weight").SelectedIndex);s.Ink=Math.Max(0,Combo("Ink").SelectedIndex);
        s.Guide=Check("Guide").IsChecked==true;s.Repeat=Check("Repeat").IsChecked==true;
        s.Date=Check("Date").IsChecked==true;s.Png=Combo("Format").SelectedIndex==1;
        double x=74-s.Left-s.Right,y=100-s.Top-s.Bottom;
        if(x<1||y<1)throw new Exception("白边过大，请保留至少 1 mm 的画面");
        Label("Dims").Text=string.Format("画面  {0:0.##} × {1:0.##} mm",x,y);
    }
    void Draw(){
        timer.Stop();
        valid=false;
        Label("Count").Text="照片   "+items.Count+"   /   相纸   "+Total;
        Label("Pages").Text=(Total==0?0:Page+1)+"  /  "+Total;
        Get<StackPanel>("Empty").Visibility=Total==0?Visibility.Visible:Visibility.Collapsed;
        Label("Selected").Text=Active==null?"每张成品  74 × 100 mm":(list.SelectedIndex%2==0?"左侧   ":"右侧   ")+Active+"    "+Math.Round(Active.Zoom*100)+"%";
        try {
            Read();
            Label("Sample").FontFamily=Print.Family(s.Font);
            Label("Status").Text="1748 × 1181 px    ·    300 DPI    ·    "+(s.Repeat?"末张可重复":"单数时右侧留空");
            if(Total==0){cache.Clear();preview.Source=null;return;}
            var pair=Pair(Page);
            foreach(var item in cache.Keys.Except(pair).ToList())cache.Remove(item);
            preview.Source=Print.Page(s,pair,p=>{
                try{if(!cache.ContainsKey(p))cache[p]=new Source(p);return cache[p];}
                catch{Label("Status").Text="无法读取 "+p+"，请检查文件";return null;}
            });
            valid=true;
        } catch(Exception e){Label("Status").Text=e.Message;preview.Source=null;}
    }
    void Add(IEnumerable<string> files){
        int old=items.Count;
        var ext=new[]{".jpg",".jpeg",".jfif",".png",".bmp",".tif",".tiff"};
        foreach(string path in files){
            IEnumerable<string> paths=Directory.Exists(path)?Directory.GetFiles(path).OrderBy(x=>x,StringComparer.CurrentCultureIgnoreCase).AsEnumerable():new[]{path};
            foreach(var f in paths)if(ext.Contains(Path.GetExtension(f).ToLowerInvariant()))items.Add(new Photo{FileName=f});
        }
        Refresh(old);
        if(old==items.Count)MessageBox.Show(w,"请选择 JPG、PNG、BMP 或 TIFF 图片。");
    }
    void Pick(){
        var dlg=new Microsoft.Win32.OpenFileDialog{Multiselect=true,Filter="照片|*.jpg;*.jpeg;*.jfif;*.png;*.bmp;*.tif;*.tiff"};
        if(dlg.ShowDialog(w)==true)Add(dlg.FileNames);
    }
    void Move(int dest){
        var p=Active;
        if(p==null||dest<0||dest>=items.Count)return;
        items.Remove(p);items.Insert(dest,p);Refresh(dest);
    }
    Point Pixel(MouseEventArgs e){
        Point pt=e.GetPosition(preview);
        double k=Math.Min(preview.ActualWidth/Print.W,preview.ActualHeight/Print.H);
        return new Point((pt.X-preview.ActualWidth/2)/k+Print.W/2,(pt.Y-preview.ActualHeight/2)/k+Print.H/2);
    }
    bool Hit(Point pt){
        if(!valid||pt.X<0||pt.X>=Print.W||pt.Y<0||pt.Y>=Print.H||Total==0)return false;
        int i=Page*2+(pt.X>=Print.W/2?1:0);
        if(i>=items.Count && !s.Repeat)return false;
        list.SelectedIndex=Math.Min(i,items.Count-1);
        return Active!=null&&cache.ContainsKey(Active);
    }
    static double Limit(double d){return Math.Min(1,Math.Max(-1,d));}
    void MouseSetup(){
        Point start=new Point();double x=0,y=0;Vector travel=new Vector();
        preview.MouseLeftButtonDown+=(o,e)=>{
            start=Pixel(e);if(!Hit(start))return;
            x=Active.X;y=Active.Y;
            Print.Pose(cache[Active],Active,Print.Box(s,0),out travel);
            preview.CaptureMouse();
        };
        preview.MouseMove+=(o,e)=>{
            if(!preview.IsMouseCaptured||Active==null)return;
            var delta=Pixel(e)-start;
            Active.X=travel.X<1?0:Limit(x+delta.X/travel.X);
            Active.Y=travel.Y<1?0:Limit(y+delta.Y/travel.Y);
            if(!timer.IsEnabled)Schedule();
        };
        preview.MouseLeftButtonUp+=(o,e)=>preview.ReleaseMouseCapture();
        preview.MouseWheel+=(o,e)=>{
            if(Hit(Pixel(e))){Active.Zoom=Math.Min(8,Math.Max(1,Active.Zoom*Math.Pow(1.1,e.Delta/120.0)));Schedule();}
        };
        Point origin=new Point();
        list.PreviewMouseLeftButtonDown+=(o,e)=>origin=e.GetPosition(list);
        list.MouseMove+=(o,e)=>{
            if(e.LeftButton==MouseButtonState.Pressed && Active!=null && (e.GetPosition(list)-origin).Length>8)
                DragDrop.DoDragDrop(list,new DataObject("PhotoIndex",list.SelectedIndex),DragDropEffects.Move);
        };
        w.Drop+=(o,e)=>{
            if(busy)return;
            if(e.Data.GetDataPresent(DataFormats.FileDrop))Add((string[])e.Data.GetData(DataFormats.FileDrop));
            else if(e.Data.GetDataPresent("PhotoIndex")){
                var row=ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject);
                if(row!=null)Move(list.ItemContainerGenerator.IndexFromContainer(row));
            }
        };
    }
    void Export(){
        if(Total==0){Pick();return;}
        Read();
        using(var dlg=new Forms.FolderBrowserDialog{Description="选择保存位置，将自动创建独立的双拼文件夹"}){
            if(dlg.ShowDialog()!=Forms.DialogResult.OK)return;
            string dir=Path.Combine(dlg.SelectedPath,"LumiPair_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
            Directory.CreateDirectory(dir);
            timer.Stop();busy=true;cache.Clear();Get<DockPanel>("Root").IsEnabled=false;
            int total=Total;
            var thread=new Thread(()=>{
                int done=0;
                var errors=new List<string>();
                for(int i=0;i<total;i++){
                    int page=i+1;
                    w.Dispatcher.Invoke(new Action(()=>Label("Status").Text="正在导出   "+page+" / "+total));
                    var pair=Pair(i);
                    try{
                        var bitmap=Print.Page(s,pair,p=>new Source(p));
                        Print.Save(bitmap,Path.Combine(dir,page.ToString("D4")+(s.Png?".png":".jpg")),s.Png);
                        done++;
                    }catch(Exception ex){errors.Add(page+"  "+pair[0]+"  "+pair[1]+"  "+ex.Message);}
                }
                string info="已导出 "+done+" / "+total+" 张相纸\n"+dir;
                if(errors.Count>0){
                    info+="\n失败的整页已跳过。\n"+errors[0];
                    try{File.WriteAllLines(Path.Combine(dir,"失败记录.txt"),errors);}catch{}
                }
                w.Dispatcher.Invoke(new Action(()=>{
                    busy=false;Get<DockPanel>("Root").IsEnabled=true;Draw();
                    Label("Status").Text="已导出 "+done+" / "+total+" 张相纸";
                    MessageBox.Show(w,info,"拾光双拼");
                }));
            });
            thread.SetApartmentState(ApartmentState.STA);thread.Start();
        }
    }
    public MainUI(){
        using(var f=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))w=(Window)XamlReader.Load(f);
        w.Height=Math.Min(w.Height,SystemParameters.WorkArea.Height);w.Width=Math.Min(w.Width,SystemParameters.WorkArea.Width);
        list=Get<ListBox>("List");preview=Get<Image>("Preview");list.ItemsSource=items;
        timer.Tick+=(o,e)=>Draw();
        w.Closing+=(o,e)=>e.Cancel=busy;
        list.SelectionChanged+=(o,e)=>Select();
        Library.Load();FontList();Click("Import",ImportFonts);
        Check("Guide").Click+=(o,e)=>Get<StackPanel>("Marks").Visibility=Check("Guide").IsChecked==true?Visibility.Visible:Visibility.Collapsed;
        foreach(string n in new[]{"Line","Weight","Ink"})Combo(n).SelectionChanged+=(o,e)=>Schedule();
        Check("Multi").Click+=(o,e)=>{
            if(Active==null)return;
            Active.Multi=Check("Multi").IsChecked==true;
            updating=true;CaptionMode();updating=false;Schedule();
        };
        Click("Licenses",()=>{
            string text="";
            foreach(string name in new[]{"longcang","mashanzheng","zhimangxing","lxgwwenkai","liujianmaocao","zcoolkuaile","zcoolqingkehuangyou","zcoolxiaowei"})
                using(var reader=new StreamReader(Application.GetResourceStream(new Uri("fonts/"+name+"-ofl.txt",UriKind.Relative)).Stream))
                    text+=reader.ReadToEnd()+"\n\n";
            new Window{Owner=w,Title="字体许可 · SIL OFL 1.1",Width=680,Height=520,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Content=new TextBox{Text=text,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}}.ShowDialog();
        });
        foreach(string n in new[]{"L","R","T","B","Lift","Size"})Field(n).TextChanged+=(o,e)=>Schedule();
        Combo("FontList").AddHandler(TextBox.TextChangedEvent,new TextChangedEventHandler((o,e)=>Schedule()));
        foreach(string n in new[]{"Guide","Date","Repeat"})Check(n).Click+=(o,e)=>Schedule();
        Combo("Fit").SelectionChanged+=(o,e)=>{
            if(!updating&&Active!=null){Active.Fill=Combo("Fit").SelectedIndex==1;Active.Reset();Schedule();}
        };
        Field("Caption").TextChanged+=(o,e)=>{if(!updating&&Active!=null){Active.Caption=Field("Caption").Text;Schedule();}};
        Click("Add",Pick);Click("Start",Pick);
        Click("Folder",()=>{using(var dlg=new Forms.FolderBrowserDialog())if(dlg.ShowDialog()==Forms.DialogResult.OK)Add(new[]{dlg.SelectedPath});});
        Click("Up",()=>Move(list.SelectedIndex-1));Click("Down",()=>Move(list.SelectedIndex+1));
        Click("ByName",()=>{items.Sort((a,b)=>StringComparer.CurrentCultureIgnoreCase.Compare(a.ToString(),b.ToString()));Refresh(0);});
        Click("ByDate",()=>{var sorted=items.OrderBy(Source.SortDate).ToList();items.Clear();items.AddRange(sorted);Refresh(0);});
        Click("Remove",()=>{int i=list.SelectedIndex;if(i>=0){items.RemoveAt(i);Refresh(i);}});
        Click("Clear",()=>{if(MessageBox.Show(w,"清空列表及照片调整？原文件会保留。","清空",MessageBoxButton.YesNo)==MessageBoxResult.Yes){items.Clear();Refresh(0);}});
        Click("Prev",()=>{if(Page>0)list.SelectedIndex=(Page-1)*2;});
        Click("Next",()=>{if(Page+1<Total)list.SelectedIndex=(Page+1)*2;});
        Click("Apply",()=>{foreach(var p in items){p.Fill=Combo("Fit").SelectedIndex==1;p.Reset();}Schedule();});
        Click("Rotate",()=>{if(Active!=null){Active.Turns=(Active.Turns+1)%4;Active.Reset();Schedule();}});
        Click("Reset",()=>{if(Active!=null){Active.Turns=0;Active.Fill=false;Active.Reset();Select();}});
        Click("Default",()=>ShowSettings(new Settings()));
        Click("Color",()=>{using(var dlg=new Forms.ColorDialog{FullOpen=true,Color=System.Drawing.ColorTranslator.FromHtml(s.Paper)})
            if(dlg.ShowDialog()==Forms.DialogResult.OK){Combo("Paper").SelectedIndex=-1;s.Paper=System.Drawing.ColorTranslator.ToHtml(dlg.Color);Schedule();}});
        var serializer=new XmlSerializer(typeof(Settings));
        Click("Save",()=>{
            Read();var dlg=new Microsoft.Win32.SaveFileDialog{Filter="排版模板|*.xml"};
            if(dlg.ShowDialog(w)==true)using(var file=dlg.OpenFile())serializer.Serialize(file,s);
        });
        Click("Load",()=>{
            var dlg=new Microsoft.Win32.OpenFileDialog{Filter="排版模板|*.xml"};
            if(dlg.ShowDialog(w)==true)using(var file=dlg.OpenFile()){
                var xml=new System.Xml.XmlDocument{XmlResolver=null};xml.Load(file);
                var settings=(Settings)serializer.Deserialize(new System.Xml.XmlNodeReader(xml));
                if(xml.DocumentElement["Mirror"]==null){settings.Mirror=false;settings.Lift=0;}
                ColorConverter.ConvertFromString(settings.Paper);ShowSettings(settings);
            }
        });
        Click("Export",Export);
        Combo("Paper").ItemsSource=new[]{"经典纯白","奶油暖白","复古燕麦","樱花粉","薄荷绿","晴空蓝","雾紫"}.Select((name,i)=>{
            var panel=new StackPanel{Orientation=Orientation.Horizontal};
            panel.Children.Add(new Border{Width=28,Height=16,Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(papers[i])),BorderBrush=Brushes.LightGray,BorderThickness=new Thickness(1)});
            panel.Children.Add(new TextBlock{Text="   "+name});return panel;
        }).ToArray();
        Combo("Paper").SelectionChanged+=(o,e)=>{int i=Combo("Paper").SelectedIndex;if(!updating&&i>=0){s.Paper=papers[i];Schedule();}};
        Check("Mirror").Click+=(o,e)=>Sides();
        Click("Setup",SetupPrinter);
        Click("Now",()=>Send(false));Click("Batch",()=>Send(true));
        MouseSetup();ShowSettings(s);Draw();
    }
    [STAThread] static void Main(string[] args){
        try{
            var app=new Application();
            app.DispatcherUnhandledException+=(o,e)=>{MessageBox.Show(e.Exception.Message);e.Handled=true;};
            var ui=new MainUI();
            if(args.Length==1&&args[0]=="--test"){ui.Test();if(Environment.GetEnvironmentVariable("LUMIPAIR_SAMPLE")=="1")Specimen();return;}
            if(args.Length>0)ui.Add(args);
            app.Run(ui.w);
        }catch(Exception ex){
            if(args.Length==1&&args[0]=="--test"){File.WriteAllText("test-error.log",ex.ToString());Environment.ExitCode=1;}
            else MessageBox.Show(ex.ToString());
        }
    }
    static void Specimen(){
        var v=new DrawingVisual();
        using(var d=v.RenderOpen()){
            d.DrawRectangle(Brushes.White,null,new Rect(0,0,840,160*Print.Hand.Length));
            var p=new Photo{Multi=true,Caption="和你一起看海的夏天\n青岛  2026.07.16"};
            for(int i=0;i<Print.Hand.Length;i++){
                var s=new Settings{Font=Print.Hand[i],Size=11};
                var ft=Print.Typeset(s,p,580);
                d.DrawText(new FormattedText(s.Font,System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                    new Typeface("Microsoft YaHei UI"),23,Brushes.Teal,1.0),new Point(38,160*i+64));
                d.DrawText(ft,new Point(220,i*160+(160-ft.Height)/2));
                if(i>0)d.DrawRectangle(Brushes.Gainsboro,null,new Rect(32,i*160,776,1));
            }
        }
        var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(840,160*Print.Hand.Length,96,96,PixelFormats.Pbgra32);
        bmp.Render(v);Print.Save(bmp,"八款字体对照.png",true);
    }
    static void previewPixel(System.Windows.Media.Imaging.BitmapSource b,int y,byte[] row){
        b.CopyPixels(new Int32Rect(Print.W/2-5,y,10,1),row,40,0);
    }
    void Test(){
        w.Measure(new Size(1180,780));w.Arrange(new Rect(0,0,1180,780));w.UpdateLayout();
        string dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());Directory.CreateDirectory(dir);
        var names=new List<string>();
        for(int i=0;i<3;i++){
            string path=Path.Combine(dir,i+".png");names.Add(path);
            using(var bmp=new System.Drawing.Bitmap(i==0?300:400,i==0?400:i==1?300:400))
            using(var g=System.Drawing.Graphics.FromImage(bmp)){
                g.Clear(i==0?System.Drawing.Color.Red:System.Drawing.Color.Blue);
                if(i==1)g.FillRectangle(System.Drawing.Brushes.Green,0,0,100,300);
                bmp.Save(path,System.Drawing.Imaging.ImageFormat.Png);
            }
        }
        Add(names);Draw();
        if(Total!=2||!valid)throw new Exception(Label("Status").Text);
        foreach(bool png in new[]{true,false}){
            string output=Path.Combine(dir,png?"out.png":"out.jpg");
            Print.Save((System.Windows.Media.Imaging.BitmapSource)preview.Source,output,png);
            using(var b=new System.Drawing.Bitmap(output)){
                if(b.Width!=1748||b.Height!=1181||Math.Abs(b.HorizontalResolution-300)>1||
                b.GetPixel(115,105).R<220||b.GetPixel(115,105).B>30||b.GetPixel(98,105).B<220||
                b.GetPixel(440,1005).B>30||b.GetPixel(440,1025).B<220||
                b.GetPixel(1300,125).G<90||b.GetPixel(1300,500).B<220)throw new Exception("Layout "+output+" dpi "+b.HorizontalResolution);
            }
            File.Delete(output);
        }
        if(Math.Abs(Print.Box(s,1).Right+Print.Box(s,0).Left-Print.W)>1)throw new Exception("mirror");
        using(var b=new System.Drawing.Bitmap(1200,1800)){
            using(var g=System.Drawing.Graphics.FromImage(b))PaintSheet(g,(System.Windows.Media.Imaging.BitmapSource)preview.Source,new System.Drawing.Rectangle(0,0,1200,1800));
            if(b.GetPixel(600,450).R<220||b.GetPixel(600,1350).B<220||b.GetPixel(600,900).G<220)throw new Exception("print rotation");
        }
        var ps=Automatic();if(ps==null&&Environment.GetEnvironmentVariable("CHECK_1S")=="1")throw new Exception("No 1S queue");if(ps!=null){Configure(ps);if(ps.Copies!=1||ps.DefaultPageSettings.PaperSize.Height<580)throw new Exception("paper");}
        Combo("Paper").SelectedIndex=3;Draw();
        if(s.Paper!=papers[3]||!valid)throw new Exception("paper preset");
        Combo("Paper").SelectedIndex=0;
        list.SelectedIndex=2;Draw();
        if(Pair(1)[1]!=null||!valid)throw new Exception("odd");
        Check("Repeat").IsChecked=true;Combo("Fit").SelectedIndex=1;Field("Caption").Text="测试";Draw();
        if(!valid||Pair(1)[1]!=Active||!Active.Fill)throw new Exception("repeat "+Label("Status").Text);
        foreach(string font in Print.Hand){
            Combo("FontList").Text=font;Draw();
            GlyphTypeface glyph;
            if(!valid||!new Typeface(Print.Family(font),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal).TryGetGlyphTypeface(out glyph)
                ||!glyph.FontUri.ToString().Contains("/fonts/")||!glyph.CharacterToGlyphMap.ContainsKey('海'))
                throw new Exception("Font "+font+" "+Label("Status").Text);
            Active.Caption="海边\r\n夏天";
            Active.Multi=false;
            double h=Print.Typeset(s,Active,744).Height;
            Active.Multi=true;Select();Draw();
            if(!valid||Print.Typeset(s,Active,744).Height<1.8*h||!Field("Caption").AcceptsReturn)throw new Exception("multi");
            Active.Caption="夏天一起去海边散步，记住今天的晚霞";if(Print.Typeset(s,Active,120).Height<=2*h)throw new Exception("wrap");
        }
        Check("Guide").IsChecked=true;
        for(int style=0;style<5;style++){
            Combo("Line").SelectedIndex=style;Draw();
            if(!valid)throw new Exception(Label("Status").Text);
            byte[] row=new byte[40];
            previewPixel((System.Windows.Media.Imaging.BitmapSource)preview.Source,4,row);
            if(row[20]>100||row[4]<240)throw new Exception("line "+style);
            previewPixel((System.Windows.Media.Imaging.BitmapSource)preview.Source,590,row);
            if((style==3&&row[20]<240)||(style==4&&row[20]>100))throw new Exception("ticks");
        }
        Combo("Line").SelectedIndex=0;
        for(int weight=0;weight<3;weight++){
            Combo("Weight").SelectedIndex=weight;
            for(int ink=0;ink<4;ink++){
                Combo("Ink").SelectedIndex=ink;Draw();
                string jpg=Path.Combine(dir,"mark.jpg");
                Print.Save((System.Windows.Media.Imaging.BitmapSource)preview.Source,jpg,false);
                using(var img=new System.Drawing.Bitmap(jpg)){
                    int center=Print.W/2;
                    if(Math.Abs(img.GetPixel(center,12).R-new[]{65,0,128,169}[ink])>10||
                        img.GetPixel(center+weight+1,12).R<240||img.GetPixel(center+weight,12).R>190||
                        img.GetPixel(center,40).R<240)throw new Exception("jpg cut");
                }
                File.Delete(jpg);
            }
        }
        Library.Folder=Path.Combine(dir,"fonts");
        var fontPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fonts","LongCang.ttf");
        if(File.Exists(fontPath)){
            string key=Library.Import(fontPath);
            if(Library.Import(fontPath)!=key)throw new Exception("duplicate");
            Library.Names.Clear();Library.Load();
            if(!Library.Names.ContainsKey(key))throw new Exception("reload");
            FontList();Combo("FontList").SelectedItem=key;Draw();
            if(!valid||s.Font!=key)throw new Exception("select "+s.Font);
            foreach(string f in Directory.GetFiles(Library.Folder))File.Delete(f);
            Directory.Delete(Library.Folder);
        }
        var meta=new System.Windows.Media.Imaging.BitmapMetadata("jpg");
        meta.SetQuery("/app1/ifd/{ushort=274}",(ushort)8);
        var encoder=new System.Windows.Media.Imaging.JpegBitmapEncoder();
        var phone=new Photo{FileName=Path.Combine(dir,"phone.jpg")};
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(new Source(items[1]).Pixels,null,meta,null));
        using(var f=File.Create(phone.FileName))encoder.Save(f);
        var src=new Source(phone);
        Vector travel;
        var matrix=Print.Pose(src,phone,Print.Box(s,0),out travel);
        if(src.Orientation!=8||matrix.M12>=0)throw new Exception("EXIF orientation");
        File.Delete(phone.FileName);
        Move(0);Draw();if(!valid||items[0].FileName!=names[2])throw new Exception("move");
        items.Clear();Refresh(0);Draw();if(preview.Source!=null)throw new Exception("clear");
        foreach(string file in names)File.Delete(file);
        Directory.Delete(dir);
    }
}















