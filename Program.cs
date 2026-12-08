using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Reflection;
[assembly: AssemblyTitle("DiskDelta 磁盘变化查看器")]
[assembly: AssemblyDescription("Read-only portable disk usage snapshot comparison")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
namespace DiskDelta {
 static class Program {
  [STAThread] static int Main(string[] args) {
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   try {
    if(args.Length==4 && args[0]=="--scan" && args[2]=="--output") {
     var s=Engine.Scan(args[1],Path.GetDirectoryName(Path.GetFullPath(args[3])),CancellationToken.None,null);Engine.Save(s,args[3]);return 0;
    }
    if(args.Length==5 && args[0]=="--compare" && args[3]=="--csv") {
     Engine.Export(Engine.Compare(Engine.Load(args[1]),Engine.Load(args[2])),args[4]);return 0;
    }
    string data=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data");
    if(args.Length==2 && args[0]=="--data")data=Path.GetFullPath(args[1]);
    else if(args.Length!=0)throw new ArgumentException("参数：--data <目录>；--scan <目录> --output <快照路径>；--compare <旧快照> <新快照> --csv <报告路径>");
    try {CheckData(data);}catch {
     MessageBox.Show("程序目录无法写入历史记录，请选择一个可写的数据目录，建议使用 D 盘或 U 盘。");
     using(var picker=new FolderBrowserDialog {Description="选择扫描历史保存位置"}) {
      if(picker.ShowDialog()!=DialogResult.OK)return 1;data=Path.Combine(picker.SelectedPath,"DiskDeltaData");CheckData(data);
     }
    }
    Application.Run(new MainForm(data));return 0;
   }catch(Exception ex){
    if(args.Length>0){try{File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"DiskDelta-error.log"),ex.ToString(),Encoding.UTF8);}catch{}}
    else MessageBox.Show(ex.Message,"DiskDelta",MessageBoxButtons.OK,MessageBoxIcon.Error);
    return 1;
   }
  }
  static void CheckData(string path) {Directory.CreateDirectory(path);string p=Path.Combine(path,".write-test-"+Guid.NewGuid().ToString("N"));using(File.Create(p)){}File.Delete(p);}
 }
}
