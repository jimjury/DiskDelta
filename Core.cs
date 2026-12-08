using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace DiskDelta {
 [DataContract] public class Entry {
  [DataMember] public string Path;
  [DataMember] public long Size;
  [DataMember] public long Modified;
  [DataMember] public bool Directory;
 }
 [DataContract] public class Gap {
  [DataMember] public string Path;
  [DataMember] public string Reason;
 }
 [DataContract] public class Snapshot {
  [DataMember] public int Version = 1;
  [DataMember] public string Root;
  [DataMember] public string Machine;
  [DataMember] public string Volume;
  [DataMember] public DateTime StartedUtc;
  [DataMember] public DateTime FinishedUtc;
  [DataMember] public long FreeBytes;
  [DataMember] public long TotalBytes;
  [DataMember] public List<Entry> Entries = new List<Entry>();
  [DataMember] public List<Gap> Gaps = new List<Gap>();
 }
 public class Change {
  public string Status {get;set;}
  public long Before {get;set;}
  public long After {get;set;}
  public long Delta {get;set;}
  public string Path {get;set;}
  public bool Directory {get;set;}
 }
 public static class Engine {
  public static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;
  public static string Normalize(string path) {
   var buffer=new StringBuilder(32768);
   uint n=GetFullPathNameW(path,(uint)buffer.Capacity,buffer,IntPtr.Zero);
   if(n==0 || n>=buffer.Capacity)throw new IOException("路径无效或超过 Windows 路径长度上限。");
   string p=buffer.ToString();
   if(p.StartsWith("\\\\?\\UNC\\",StringComparison.OrdinalIgnoreCase))p="\\\\"+p.Substring(8);
   else if(p.StartsWith("\\\\?\\"))p=p.Substring(4);
   return p.Length > 3 ? p.TrimEnd('\\') : p;
  }
  public static bool Under(string path, string parent) {
   return Paths.Equals(path,parent) || path.StartsWith(parent.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
  }
  public static string Parent(string path) {
   string p=path.TrimEnd('\\');int last=p.LastIndexOf('\\');
   if(last<2)return null;
   return last==2 && p[1]==':'?p.Substring(0,3):p.Substring(0,last);
  }
  static string Extended(string p) { return p.StartsWith("\\\\") ? "\\\\?\\UNC\\" + p.Substring(2) : "\\\\?\\" + p; }
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] struct FindData {
   public uint Attributes;
   public System.Runtime.InteropServices.ComTypes.FILETIME Creation, Access, Write;
   public uint SizeHigh, SizeLow, Reserved0, Reserved1;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string Name;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=14)] public string Alternate;
  }
  sealed class FindHandle : SafeHandleZeroOrMinusOneIsInvalid {
   public FindHandle() : base(true) {}
   protected override bool ReleaseHandle() { return FindClose(handle); }
  }
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern FindHandle FindFirstFileW(string path, out FindData data);
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool FindNextFileW(FindHandle handle, out FindData data);
  [DllImport("kernel32.dll")] static extern bool FindClose(IntPtr handle);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool GetVolumeInformationW(string root, StringBuilder name, uint n, out uint serial, out uint max, out uint flags, StringBuilder fs, uint len);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool GetDiskFreeSpaceExW(string path, out ulong avail, out ulong total, out ulong free);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern uint GetFullPathNameW(string path,uint size,StringBuilder buffer,IntPtr filePart);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern uint GetFileAttributesW(string path);
  static string VolumeRoot(string path) {
   if(!path.StartsWith("\\\\"))return path.Substring(0,3);
   int server=path.IndexOf('\\',2),share=server<0?-1:path.IndexOf('\\',server+1);
   return (share<0?path:path.Substring(0,share)).TrimEnd('\\')+"\\";
  }
  static string MachineId() {
   try { using(var k=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography")) return Environment.MachineName + ":" + (string)k.GetValue("MachineGuid"); }
   catch { return Environment.MachineName; }
  }
  public static Snapshot Scan(string root, string excluded, CancellationToken cancel, Action<int,string> progress) {
   root=Normalize(root);
   if(excluded!=null && Under(root,excluded)) throw new IOException("扫描位置不能位于快照保存目录内，请选择磁盘或其他文件夹。");
   uint rawAttr=GetFileAttributesW(Extended(root));
   if(rawAttr==uint.MaxValue)throw new IOException("无法访问扫描位置 (Win32 "+Marshal.GetLastWin32Error()+")");
   FileAttributes rootAttr=(FileAttributes)rawAttr;
   if ((rootAttr & FileAttributes.Directory)==0) throw new IOException("请选择文件夹或磁盘。");
   if ((rootAttr & FileAttributes.ReparsePoint)!=0) throw new IOException("扫描根目录是目录联接或符号链接，请选择它的真实目标目录。");
   var s=new Snapshot {Root=root, Machine=MachineId(), StartedUtc=DateTime.UtcNow};
   uint serial,max,flags;
   string drive=VolumeRoot(root);
   s.Volume=GetVolumeInformationW(drive,null,0,out serial,out max,out flags,null,0) ? serial.ToString("X8") : "unknown";
   var dirs=new Stack<string>(); dirs.Push(root);
   s.Entries.Add(new Entry { Path=root, Directory=true });
   int count=0;
   while(dirs.Count>0) {
    cancel.ThrowIfCancellationRequested();
    string dir=dirs.Pop();
    FindData d;
    using(var h=FindFirstFileW(Extended(dir.TrimEnd('\\')+"\\*"),out d)) {
     if(h.IsInvalid) {
      int err=Marshal.GetLastWin32Error();
      if(err!=2 && err!=18) s.Gaps.Add(new Gap {Path=dir,Reason="无法枚举 (Win32 " + err + ")"});
      continue;
     }
     bool next;
     do {
      cancel.ThrowIfCancellationRequested();
      if(d.Name!="." && d.Name!="..") {
       string p=dir.TrimEnd('\\')+"\\"+d.Name;
       if(excluded!=null && Under(p,excluded)) s.Gaps.Add(new Gap {Path=p,Reason="排除：工具扫描历史"});
       else if((d.Attributes & 0x400)!=0) s.Gaps.Add(new Gap {Path=p,Reason="跳过：目录联接、符号链接或云占位文件"});
       else {
        bool isdir=(d.Attributes & 0x10)!=0;
        long size=isdir?0:((long)d.SizeHigh<<32)|d.SizeLow;
        long write=((long)(uint)d.Write.dwHighDateTime<<32)|(uint)d.Write.dwLowDateTime;
        s.Entries.Add(new Entry {Path=p,Directory=isdir,Size=size,Modified=write});
        if(isdir) dirs.Push(p);
        count++;
        if(count%2000==0 && progress!=null) progress(count,dir);
       }
      }
      next=FindNextFileW(h,out d);
     } while(next);
     int last=Marshal.GetLastWin32Error();
     if(last!=18) s.Gaps.Add(new Gap {Path=dir,Reason="枚举中断 (Win32 " + last + ")"});
    }
   }
   cancel.ThrowIfCancellationRequested();
   var totals=s.Entries.Where(e=>e.Directory).ToDictionary(e=>e.Path,e=>e,Paths);
   // Children are always discovered after their parents; reverse order rolls totals upward.
   for(int i=s.Entries.Count-1;i>=0;i--) {
    Entry e=s.Entries[i];
    if(Paths.Equals(e.Path,root)) continue;
    Entry parent;
    if(totals.TryGetValue(Parent(e.Path),out parent)) parent.Size+=e.Size;
   }
   ulong a,t,f;
   if(GetDiskFreeSpaceExW(root,out a,out t,out f)) {s.FreeBytes=(long)f;s.TotalBytes=(long)t;}
   s.FinishedUtc=DateTime.UtcNow;
   if(progress!=null) progress(count,"完成");
   return s;
  }
  static DataContractJsonSerializer Serializer() {
   return new DataContractJsonSerializer(typeof(Snapshot),new DataContractJsonSerializerSettings { MaxItemsInObjectGraph=int.MaxValue });
  }
  public static void Save(Snapshot s,string path) {
   string temp=path+".tmp-"+Guid.NewGuid().ToString("N");
   try {
    using(var f=File.Create(temp)) using(var z=new GZipStream(f,CompressionMode.Compress)) Serializer().WriteObject(z,s);
    if(File.Exists(path)) throw new IOException("快照文件已存在，不覆盖已有记录。");
    File.Move(temp,path);
   } finally {if(File.Exists(temp)) File.Delete(temp);}
  }
  public static Snapshot Load(string path) {
   using(var f=File.OpenRead(path)) using(var z=new GZipStream(f,CompressionMode.Decompress)) {
    var s=(Snapshot)Serializer().ReadObject(z);
    if(s==null || s.Version!=1 || s.Entries==null || s.Gaps==null || string.IsNullOrEmpty(s.Root)) throw new IOException("快照格式不支持或损坏。");
    return s;
   }
  }
  sealed class Coverage {
   HashSet<string> gaps=new HashSet<string>(Paths), ancestors=new HashSet<string>(Paths);
   public Coverage(Snapshot s) {
    foreach(var g in s.Gaps) {
     string p=g.Path;gaps.Add(p);
     while(!string.IsNullOrEmpty(p)) {ancestors.Add(p);p=Parent(p);}
    }
   }
   public bool Covers(Entry e) {
    if(e.Directory && ancestors.Contains(e.Path))return false;
    string p=e.Path;
    while(!string.IsNullOrEmpty(p)) {if(gaps.Contains(p))return false;p=Parent(p);}
    return true;
   }
  }
  public static List<Change> Compare(Snapshot before,Snapshot after) {
   if(!Paths.Equals(before.Root,after.Root) || before.Machine!=after.Machine || before.Volume!=after.Volume)
    throw new IOException("两次扫描必须来自同一台电脑、同一磁盘和同一目录，无法比较这两个快照。");
   var old=before.Entries.ToDictionary(e=>e.Path,Paths);
   var newer=after.Entries.ToDictionary(e=>e.Path,Paths);
   var oldCoverage=new Coverage(before);var newCoverage=new Coverage(after);
   var result=new List<Change>();
   foreach(string path in old.Keys.Union(newer.Keys,Paths)) {
    Entry a,b;old.TryGetValue(path,out a);newer.TryGetValue(path,out b);
    Entry e=b??a;
    string status=null;
    if(!oldCoverage.Covers(a??e) || !newCoverage.Covers(b??e)) status="覆盖不全";
    else if(a==null) status="新增";
    else if(b==null) status="删除";
    else if(a.Directory!=b.Directory) status="类型改变";
    else if(b.Size>a.Size) status="变大";
    else if(b.Size<a.Size) status="变小";
    else if(!b.Directory && b.Modified!=a.Modified) status="修改";
    if(status!=null) result.Add(new Change {Path=path,Directory=e.Directory,Before=a==null?0:a.Size,After=b==null?0:b.Size,Delta=(b==null?0:b.Size)-(a==null?0:a.Size),Status=status});
   }
   return result.OrderByDescending(c=>Math.Abs(c.Delta)).ToList();
  }
  public static string Size(long n) {
   string sign=n<0?"-":""; double v=Math.Abs((double)n); string[] u={"B","KiB","MiB","GiB","TiB"};int i=0;
   while(v>=1024 && i<u.Length-1){v/=1024;i++;}
   return sign+v.ToString(i==0?"0":"0.00")+" "+u[i];
  }
  static string Csv(string text) {
   if(text.Length>0 && ("=+-@\t\r\n".IndexOf(text[0])>=0)) text="'"+text;
   return "\""+text.Replace("\"","\"\"")+"\"";
  }
  public static void Export(IEnumerable<Change> rows,string path) {
   using(var w=new StreamWriter(path,false,new UTF8Encoding(true))) {
    w.WriteLine("状态,类型,之前字节,现在字节,变化字节,路径");
    foreach(var c in rows) w.WriteLine(Csv(c.Status)+","+Csv(c.Directory?"目录":"文件")+","+c.Before+","+c.After+","+c.Delta+","+Csv(c.Path));
   }
  }
 }
}
