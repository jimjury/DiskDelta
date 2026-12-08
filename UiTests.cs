using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace DiskDelta {
 static class UiTests {
  static int checks;
  static T Get<T>(object o,string field){return (T)o.GetType().GetField(field,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(o);}
  static void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS UI "+label);checks++;}
  static async Task Idle(MainForm f){for(int i=0;i<1200;i++){await Task.Delay(50);if(!Get<bool>(f,"busy"))return;}throw new Exception("UI operation timeout");}
  [STAThread] static int Main(string[] args) {
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   string work=Path.GetFullPath(args[0]);Directory.CreateDirectory(work);
   string fixture=Path.Combine(work,"ui-fixture-"+Guid.NewGuid().ToString("N")),data=Path.Combine(work,"ui-data-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(fixture);Directory.CreateDirectory(data);
   File.WriteAllBytes(Path.Combine(fixture,"growing-cache.bin"),new byte[1024]);
   File.WriteAllBytes(Path.Combine(fixture,"deleted-cache.bin"),new byte[2048]);
   Directory.CreateDirectory(Path.Combine(fixture,"文档"));File.WriteAllText(Path.Combine(fixture,"文档","你好.txt"),"hello");
   int result=1;var f=new MainForm(data);f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-16000,-16000);
   f.Shown+=async delegate {
    try {
     Get<ComboBox>(f,"root").Text=fixture;
     Get<Button>(f,"scan").PerformClick();await Idle(f);
     Check(Directory.GetFiles(data,"*.snapshot.gz").Length==1,"first scan saves baseline");
     Check(Get<DataGridView>(f,"largest").Rows.Count==3,"large files populated");
     File.WriteAllBytes(Path.Combine(fixture,"growing-cache.bin"),new byte[4096]);File.Delete(Path.Combine(fixture,"deleted-cache.bin"));File.WriteAllBytes(Path.Combine(fixture,"new-download.zip"),new byte[8192]);
     Get<Button>(f,"scan").PerformClick();await Idle(f);
     Check(Directory.GetFiles(data,"*.snapshot.gz").Length==2,"second scan saves history");
     var rows=Get<DataGridView>(f,"files");Check(rows.Rows.Count==3,"automatic file-level comparison");
     Check(Get<Label>(f,"headline").Text.Contains("剩余空间变化"),"free space change displayed");
     Get<TextBox>(f,"search").Text="growing-cache";Check(rows.Rows.Count==1,"path filter");Get<TextBox>(f,"search").Text="";
     Get<ComboBox>(f,"kind").SelectedItem="新增";Check(rows.Rows.Count==1,"status filter");Get<ComboBox>(f,"kind").SelectedIndex=0;
     Get<Button>(f,"compare").PerformClick();await Idle(f);Check(rows.Rows.Count==3,"history comparison button");
     // Exercise sorting handler with real DataGridView column events and numeric byte values.
     typeof(MainForm).GetMethod("SortColumn",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f,new object[]{rows,new DataGridViewCellMouseEventArgs(rows.Columns["Delta"].Index,-1,0,0,new MouseEventArgs(MouseButtons.Left,1,0,0,0))});
     Check(((Change)rows.Rows[0].DataBoundItem).Delta==8192,"numeric sorting");
     Get<TabControl>(f,"tabs").SelectedIndex=1;Check(Get<DataGridView>(f,"dirs").Rows.Count>0,"directory changes tab");
     Get<TabControl>(f,"tabs").SelectedIndex=2;Check(Get<DataGridView>(f,"largest").Rows.Count==3,"large files tab");
     Get<TabControl>(f,"tabs").SelectedIndex=0;
     using(var bitmap=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bitmap,new Rectangle(Point.Empty,f.Size));bitmap.Save(Path.Combine(work,"ui-screenshot.png"),System.Drawing.Imaging.ImageFormat.Png);}
     Check(File.Exists(Path.Combine(work,"ui-screenshot.png")),"window rendered to screenshot");
     int saved=Directory.GetFiles(data,"*.snapshot.gz").Length;
     // A tiny three-file scan can finish before the next button click on fast runners.
     // Use enough directories that cancellation happens while enumeration is active.
     string cancelFixture=Path.Combine(work,"cancel-fixture-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(cancelFixture);
     for(int i=0;i<2048;i++)Directory.CreateDirectory(Path.Combine(cancelFixture,i.ToString("D4")));
     Get<ComboBox>(f,"root").Text=cancelFixture;
     Get<Button>(f,"scan").PerformClick();Get<Button>(f,"stop").PerformClick();await Idle(f);
     Check(Directory.GetFiles(data,"*.snapshot.gz").Length==saved,"cancel leaves history intact");
     Check(Get<Button>(f,"scan").Enabled,"controls recover after cancellation");
     Get<ComboBox>(f,"root").Text=fixture;
     var visual=Get<Overview>(f,"overview");Get<TabControl>(f,"tabs").SelectedIndex=4;
     visual.Navigate(Path.Combine(fixture,"文档"));Check(Get<Label>(visual,"location").Text.EndsWith("文档"),"visualization drills into subdirectory");
     var typeRows=(System.Collections.Generic.List<TypeSummary>)Get<DataGridView>(visual,"types").DataSource;
     Check(typeRows.Count==1 && typeRows[0].Extension==".txt" && typeRows[0].Count==1,"file extension totals");
     visual.FilterExtension(".bin");Check(Get<TabControl>(f,"tabs").SelectedIndex==2 && Get<DataGridView>(f,"largest").Rows.Count==1,"type filter links to large-file list");
     Get<ComboBox>(f,"extension").SelectedIndex=0;visual.FilterPath(Path.Combine(fixture,"文档"));Check(Get<TextBox>(f,"search").Text.EndsWith("文档\\"),"directory map links to change filter");
     Get<TextBox>(f,"search").Text="";Get<TabControl>(f,"tabs").SelectedIndex=4;visual.Navigate(fixture);
     using(var bitmap=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bitmap,new Rectangle(Point.Empty,f.Size));bitmap.Save(Path.Combine(work,"overview-screenshot.png"),System.Drawing.Imaging.ImageFormat.Png);}
     Check(Get<TileMap>(visual,"map").Width>100,"space map rendered");
     Check(Get<TileMap>(visual,"map").Width>f.ClientSize.Width/2,"visualization receives majority of window width");
     f.Size=new Size(1060,700);Application.DoEvents();
     Check(Get<TileMap>(visual,"map").Width>400,"minimum window layout");
     Console.WriteLine("All "+checks+" GUI checks passed.");result=0;
    }catch(Exception ex){Console.Error.WriteLine(ex);}finally{f.Close();}
   };
   Application.Run(f);return result;
  }
 }
}
