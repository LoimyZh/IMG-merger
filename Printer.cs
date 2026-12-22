using System;
using System.Linq;
using System.Drawing.Printing;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using G=System.Drawing;
using Forms=System.Windows.Forms;

partial class MainUI {
    PrinterSettings printer;
    static PrinterSettings Automatic(){
        var names=PrinterSettings.InstalledPrinters.Cast<string>().Where(n=>
            n.IndexOf("Photo Printer 1S",StringComparison.OrdinalIgnoreCase)>=0||n.Contains("照片打印机1S")).ToArray();
        return names.Length==1?new PrinterSettings{PrinterName=names[0]}:null;
    }
    static PaperSize Six(PrinterSettings ps){
        if(ps==null||!ps.IsValid)throw new Exception("请先在打印设置选择可用的 1S 打印机。");
        var size=ps.PaperSizes.Cast<PaperSize>().Where(p=>p.Width>=390&&p.Width<=402&&p.Height>=580&&p.Height<=602)
            .OrderBy(p=>Math.Abs(p.Width-394)+Math.Abs(p.Height-583)).FirstOrDefault();
        if(size==null)throw new Exception("驱动未提供 100 × 148 mm 或 4 × 6 英寸纸型，已停止打印。");
        return size;
    }
    static void Configure(PrinterSettings ps){
        var paper=Six(ps);
        ps.Copies=1;ps.PrintRange=PrintRange.AllPages;
        var page=ps.DefaultPageSettings;
        page.PaperSize=paper;page.Landscape=false;
        page.Margins=new Margins(0,0,0,0);
        if(ps.SupportsColor)page.Color=true;
    }
    void SetupPrinter(){
        using(var dlg=new Forms.PageSetupDialog()){
            var ps=printer==null?Automatic()??new PrinterSettings():(PrinterSettings)printer.Clone();
            dlg.PrinterSettings=ps;
            dlg.PageSettings=ps.DefaultPageSettings;
            dlg.AllowMargins=false;dlg.AllowOrientation=false;
            if(dlg.ShowDialog()!=Forms.DialogResult.OK)return;
            ps=dlg.PrinterSettings;
            var paper=Six(ps);
            if(dlg.PageSettings.PaperSize.Width!=paper.Width||dlg.PageSettings.PaperSize.Height!=paper.Height)
                throw new Exception("双拼仅支持 6 寸，请重新选择 4 × 6 或 100 × 148 mm。");
            ps.DefaultPageSettings.PrinterResolution=dlg.PageSettings.PrinterResolution;
            Configure(ps);printer=ps;
            Get<System.Windows.Controls.Button>("Now").ToolTip="直接打印一张至 "+ps.PrinterName;
            Label("Status").Text=ps.PrinterName+" · "+paper.PaperName;
        }
    }
    // The IPP queue uses portrait 4x6. Rotate the entire sheet exactly once.
    static void PaintSheet(G.Graphics g,BitmapSource page,G.Rectangle bounds){
        using(var stream=new MemoryStream()){
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(page));enc.Save(stream);
            stream.Position=0;
            using(var bitmap=new G.Bitmap(stream)){
                bitmap.RotateFlip(G.RotateFlipType.Rotate90FlipNone);
                g.InterpolationMode=G.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=G.Drawing2D.PixelOffsetMode.HighQuality;
                g.DrawImage(bitmap,bounds,0,0,bitmap.Width,bitmap.Height,G.GraphicsUnit.Pixel);
            }
        }
    }
    void Send(bool all){
        if(busy||Total==0){if(Total==0)MessageBox.Show(w,"请先添加照片。");return;}
        Read();
        var ps=printer==null?Automatic():(PrinterSettings)printer.Clone();
        Configure(ps);
        int first=all?0:Page,count=all?Total:1;
        if(all&&MessageBox.Show(w,"向 "+ps.PrinterName+" 发送全部 "+count+" 张 6 寸相纸？","确认批量打印",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        busy=true;timer.Stop();Get<System.Windows.Controls.DockPanel>("Root").IsEnabled=false;
        var thread=new System.Threading.Thread(()=>{
            string result;
            try{
                using(var doc=new PrintDocument()){
                    doc.PrinterSettings=ps;doc.DefaultPageSettings=ps.DefaultPageSettings;
                    doc.DocumentName="LumiPair · 拾光双拼 · "+count+" 张";doc.PrintController=new StandardPrintController();
                    int index=0;
                    var sheet=Print.Page(s,Pair(first),p=>new Source(p));
                    doc.PrintPage+=(o,e)=>{
                        if(index>0)sheet=Print.Page(s,Pair(first+index),p=>new Source(p));
                        if(e.PageBounds.Width<390||e.PageBounds.Width>402||e.PageBounds.Height<580||e.PageBounds.Height>602)
                            throw new Exception("驱动纸型不匹配。");
                        var area=e.PageBounds;
                        float x=e.PageSettings.HardMarginX,y=e.PageSettings.HardMarginY;
                        if(x>=0&&x<50&&y>=0&&y<50)e.Graphics.TranslateTransform(-x,-y);
                        PaintSheet(e.Graphics,sheet,area);
                        e.HasMorePages=++index<count;
                    };
                    doc.Print();
                    result="已提交 "+count+" 张至 "+ps.PrinterName;
                }
            }catch(Exception ex){result="打印中断，请先检查队列再重试。"+ex.Message;}
            w.Dispatcher.Invoke(new Action(()=>{
                busy=false;Get<System.Windows.Controls.DockPanel>("Root").IsEnabled=true;
                Draw();Label("Status").Text=result;
                if(result.StartsWith("打印中断"))MessageBox.Show(w,result);
            }));
        });
        thread.SetApartmentState(System.Threading.ApartmentState.STA);thread.Start();
    }
}
