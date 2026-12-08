using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
namespace DiskDelta {
 static class Tests {
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateDirectoryW(string path,IntPtr security);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr sec,uint creation,uint flags,IntPtr template);
  static int count;
  static void Check(bool ok,string message){if(!ok)throw new Exception(message);Console.WriteLine("PASS "+message);count++;}
  static void Put(string p,int n){File.WriteAllBytes(p,new byte[n]);}
  static int Main(string[] args) {
   string test=Path.GetFullPath(args.Length>0?args[0]:"test-output");
   Directory.CreateDirectory(test);string root=Path.Combine(test,"fixture-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
   try {
    Put(Path.Combine(root,"grow.dat"),100);Put(Path.Combine(root,"shrink.dat"),100);Put(Path.Combine(root,"delete.dat"),100);Put(Path.Combine(root,"modify.dat"),100);
    Directory.CreateDirectory(Path.Combine(root,"子目录"));Put(Path.Combine(root,"子目录","测试.dat"),37);
    var a=Engine.Scan(root,null,CancellationToken.None,null);
    Put(Path.Combine(root,"grow.dat"),130);Put(Path.Combine(root,"shrink.dat"),60);File.Delete(Path.Combine(root,"delete.dat"));Put(Path.Combine(root,"new.dat"),71);
    File.SetLastWriteTimeUtc(Path.Combine(root,"modify.dat"),DateTime.UtcNow.AddHours(-3));
    var b=Engine.Scan(root,null,CancellationToken.None,null);var rows=Engine.Compare(a,b);
    Check(rows.Any(c=>c.Path.EndsWith("grow.dat") && c.Status=="变大" && c.Delta==30),"grown file");
    Check(rows.Any(c=>c.Path.EndsWith("shrink.dat") && c.Status=="变小" && c.Delta==-40),"shrunk file");
    Check(rows.Any(c=>c.Path.EndsWith("delete.dat") && c.Status=="删除"),"deleted file");
    Check(rows.Any(c=>c.Path.EndsWith("new.dat") && c.Status=="新增"),"added file");
    Check(rows.Any(c=>c.Path.EndsWith("modify.dat") && c.Status=="修改"),"same-size metadata change");
    Check(a.Entries.Single(e=>e.Path==root).Size==437,"directory aggregation");
    Check(a.Entries.Any(e=>e.Path.EndsWith("测试.dat")),"Unicode filenames");
    string longDir=root;for(int depth=0;depth<8;depth++){longDir=Path.Combine(longDir,"long-path-segment-0123456789");if(!CreateDirectoryW("\\\\?\\"+longDir,IntPtr.Zero))throw new Exception("Cannot create long path fixture");}
    using(var handle=CreateFileW("\\\\?\\"+Path.Combine(longDir,"long.dat"),0x40000000,0,IntPtr.Zero,2,0x80,IntPtr.Zero)){if(handle.IsInvalid)throw new Exception("Cannot create long file fixture");}
    var longScan=Engine.Scan(root,null,CancellationToken.None,null);
    Check(longScan.Entries.Any(e=>e.Path.Length>260 && e.Path.EndsWith("long.dat")),"long-path native enumeration and aggregation");
    var longScan2=Engine.Scan(root,null,CancellationToken.None,null);Check(Engine.Compare(longScan,longScan2).Count==0,"long-path snapshot comparison");
    Check(Engine.Scan(longDir,null,CancellationToken.None,null).Entries.Count==2,"long-path scan root");
    string snap=Path.Combine(test,Guid.NewGuid().ToString("N")+".snapshot.gz");Engine.Save(b,snap);var loaded=Engine.Load(snap);
    Check(loaded.Entries.Count==b.Entries.Count && Engine.Compare(b,loaded).Count==0,"compressed snapshot roundtrip");
    bool immutable=false;try{Engine.Save(b,snap);}catch(IOException){immutable=true;}Check(immutable,"existing snapshots never overwritten");
    var canceled=new CancellationTokenSource();canceled.Cancel();bool stopped=false;try{Engine.Scan(root,null,canceled.Token,null);}catch(OperationCanceledException){stopped=true;}Check(stopped,"cancellation stops scan");
    b.Gaps.Add(new Gap {Path=Path.Combine(root,"delete.dat"),Reason="permission"});rows=Engine.Compare(a,b);
    Check(rows.Any(c=>c.Path.EndsWith("delete.dat") && c.Status=="覆盖不全"),"inaccessible item never reported as deletion");
    Check(rows.Single(c=>c.Path==root).Status=="覆盖不全","partial directory totals labeled");
    b.Machine="other computer";bool rejected=false;try{Engine.Compare(a,b);}catch(IOException){rejected=true;}Check(rejected,"cross-machine comparisons rejected");b.Machine=a.Machine;
    b.Volume="other volume";rejected=false;try{Engine.Compare(a,b);}catch(IOException){rejected=true;}Check(rejected,"cross-volume comparisons rejected");b.Volume=a.Volume;
    string csv=Path.Combine(test,"export.csv");Engine.Export(new[]{new Change{Status="新增",Path="=SUM(1,2)\"danger"}},csv);
    string contents=File.ReadAllText(csv);Check(contents.Contains("'=SUM") && contents.Contains("\"\"danger"),"CSV formula protection and escaping");
    var excluded=Engine.Scan(root,Path.Combine(root,"子目录"),CancellationToken.None,null);
    Check(!excluded.Entries.Any(e=>e.Path.EndsWith("测试.dat")) && excluded.Gaps.Any(g=>g.Reason.StartsWith("排除")),"snapshot directory exclusion");
    Check(Engine.Under(@"C:\test\x",@"C:\test") && !Engine.Under(@"C:\testing",@"C:\test"),"directory boundary matching");
    string junction=Path.Combine(root,"junction"),target=Path.Combine(test,"target-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(target);Put(Path.Combine(target,"outside.dat"),77);
    var start=new ProcessStartInfo("cmd.exe","/d /c mklink /J \""+junction+"\" \""+target+"\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
    using(var p=Process.Start(start)){p.StandardOutput.ReadToEnd();p.StandardError.ReadToEnd();p.WaitForExit();Check(p.ExitCode==0,"junction fixture creation");}
    var linked=Engine.Scan(root,null,CancellationToken.None,null);
    Check(!linked.Entries.Any(e=>e.Path.EndsWith("outside.dat")) && linked.Gaps.Any(g=>g.Path==junction),"junction not followed or double counted");
    rejected=false;try{Engine.Scan(junction,null,CancellationToken.None,null);}catch(IOException){rejected=true;}Check(rejected,"junction root rejected with actionable message");
    rejected=false;try{Engine.Scan(root,test,CancellationToken.None,null);}catch(IOException){rejected=true;}Check(rejected,"history subtree cannot be scanned as root");
    Console.WriteLine("All "+count+" checks passed. Fixture: "+root);return 0;
   }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
  }
 }
}
