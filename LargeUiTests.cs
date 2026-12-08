using System;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace DiskDelta {
 static class LargeUiTests {
  static T Field<T>(object o,string name){return (T)o.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(o);}
  [STAThread] static int Main(string[] args) {
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   int result=1;var f=new MainForm(Path.GetFullPath(args[0]));f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-16000,-16000);
   f.Shown+=async delegate {
    var timer=Stopwatch.StartNew();
    try {
     Field<ComboBox>(f,"baseline").SelectedIndex=0;Field<ComboBox>(f,"target").SelectedIndex=0;Field<Button>(f,"compare").PerformClick();
     for(int i=0;i<1200;i++){await Task.Delay(100);if(!Field<bool>(f,"busy"))break;}
     if(Field<bool>(f,"busy"))throw new Exception("Large snapshot UI timeout");
     var s=Field<Snapshot>(f,"current");if(s==null)throw new Exception("Snapshot not loaded");
     if(Field<DataGridView>(f,"files").Rows.Count!=0)throw new Exception("Self comparison must be empty");
     if(Field<DataGridView>(f,"largest").Rows.Count!=Math.Min(10000,s.Entries.FindAll(e=>!e.Directory).Count))throw new Exception("Large file display count");
     Field<TabControl>(f,"tabs").SelectedIndex=4;
     using(var bitmap=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bitmap,new Rectangle(Point.Empty,f.Size));bitmap.Save(args[1],System.Drawing.Imaging.ImageFormat.Png);}
     Field<TextBox>(f,"search").Text="CrashDumps";Field<TextBox>(f,"search").Text="";
     Console.WriteLine("PASS large snapshot UI; entries="+s.Entries.Count+"; gaps="+s.Gaps.Count+"; elapsed="+timer.Elapsed.TotalSeconds.ToString("0.0")+"s; workingSetMiB="+(Process.GetCurrentProcess().WorkingSet64/1048576));result=0;
    }catch(Exception ex){Console.Error.WriteLine(ex);}finally{f.Close();}
   };Application.Run(f);return result;
  }
 }
}
