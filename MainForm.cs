using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DiskDelta {
 public class MainForm : Form {
  string data;
  ComboBox root=new ComboBox(), baseline=new ComboBox(), target=new ComboBox(), kind=new ComboBox(),extension=new ComboBox();
  Overview overview=new Overview();
  Snapshot overviewSnapshot;
  TextBox search=new TextBox();
  Label headline=new Label(), detail=new Label(), progress=new Label();
  Button scan=new Button(), stop=new Button(), compare=new Button(), export=new Button();
  TabControl tabs=new TabControl();
  DataGridView files=Grid(), dirs=Grid(), largest=Grid(), gaps=Grid();
  CancellationTokenSource cancel;
  Snapshot current, previous;
  List<Change> changes=new List<Change>();
  Dictionary<DataGridView,List<Change>> shown=new Dictionary<DataGridView,List<Change>>();
  bool busy;
  bool loadingFilters;
  public MainForm(string folder) {
   data=folder; Text="DiskDelta · 磁盘变化查看器"; AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;MinimumSize=new Size(1060,700); Size=new Size(1280,850);
   StartPosition=FormStartPosition.CenterScreen; Font=new Font("Microsoft YaHei UI",9F); BackColor=Color.FromArgb(245,247,250);
   var layout=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=7,Padding=new Padding(18)};
   layout.RowStyles.Add(new RowStyle(SizeType.Absolute,52));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,43));
   layout.RowStyles.Add(new RowStyle(SizeType.Absolute,46));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,78));
   layout.RowStyles.Add(new RowStyle(SizeType.Absolute,40));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,45));
   Controls.Add(layout);
   var title=new Label {Text="DiskDelta",Dock=DockStyle.Fill,Font=new Font(Font.FontFamily,20,FontStyle.Bold),ForeColor=Color.FromArgb(20,43,64)};layout.Controls.Add(title,0,0);
   var bar=new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=false};
   bar.Controls.Add(new Label {Text="扫描位置",AutoSize=true,Margin=new Padding(0,8,8,0)});
   root.Width=340;root.DropDownStyle=ComboBoxStyle.DropDown;
   foreach(var d in DriveInfo.GetDrives()) if(d.DriveType==DriveType.Fixed || d.DriveType==DriveType.Removable) root.Items.Add(d.Name);
   root.Text=Path.GetPathRoot(Environment.SystemDirectory);bar.Controls.Add(root);
   bar.Controls.Add(Button("选择文件夹",delegate {using(var f=new FolderBrowserDialog()) if(f.ShowDialog()==DialogResult.OK) root.Text=f.SelectedPath;}));
   scan=Button("开始扫描",async delegate {await Scan();});scan.BackColor=Color.FromArgb(14,116,123);scan.ForeColor=Color.White;bar.Controls.Add(scan);
   stop=Button("取消",delegate {if(cancel!=null)cancel.Cancel();});stop.Enabled=false;bar.Controls.Add(stop);
   bar.Controls.Add(Button("以管理员重开",delegate {Admin();}));layout.Controls.Add(bar,0,1);
   var history=new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=false};
   history.Controls.Add(new Label {Text="基准快照",AutoSize=true,Margin=new Padding(0,8,8,0)});
   baseline.Width=310;baseline.DropDownStyle=ComboBoxStyle.DropDownList;history.Controls.Add(baseline);
   history.Controls.Add(new Label {Text="对比快照",AutoSize=true,Margin=new Padding(8,8,8,0)});
   target.Width=310;target.DropDownStyle=ComboBoxStyle.DropDownList;history.Controls.Add(target);
   compare=Button("加载并对比",async delegate {await LoadSelection();});history.Controls.Add(compare);
   history.Controls.Add(Button("历史目录",delegate {OpenFolder(data);}));layout.Controls.Add(history,0,2);
   var summary=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,BackColor=Color.White,Padding=new Padding(10,5,10,5)};
   summary.RowStyles.Add(new RowStyle(SizeType.Absolute,30));summary.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   headline.Text="第一次扫描建立基准，下次扫描自动对比";headline.Dock=DockStyle.Fill;headline.Font=new Font(Font.FontFamily,12,FontStyle.Bold);headline.ForeColor=Color.FromArgb(14,116,123);
   detail.Text="只读扫描，不删除文件。历史保存在程序旁的 Data 文件夹；建议将程序放在 D 盘或 U 盘。";detail.Dock=DockStyle.Fill;
   summary.Controls.Add(headline,0,0);summary.Controls.Add(detail,0,1);layout.Controls.Add(summary,0,3);
   var filter=new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=false};
   filter.Controls.Add(new Label {Text="路径筛选",AutoSize=true,Margin=new Padding(0,8,8,0)});search.Width=330;filter.Controls.Add(search);
   kind.DropDownStyle=ComboBoxStyle.DropDownList;kind.Width=125;kind.Items.AddRange(new object[]{"全部","新增","变大","变小","删除","修改","类型改变","覆盖不全"});kind.SelectedIndex=0;filter.Controls.Add(kind);
   extension.DropDownStyle=ComboBoxStyle.DropDownList;extension.Width=125;extension.Items.Add("所有类型");extension.SelectedIndex=0;filter.Controls.Add(extension);
   export=Button("导出当前列表 CSV",delegate {Export();});filter.Controls.Add(export);
   filter.Controls.Add(Button("使用说明",delegate {Help();}));layout.Controls.Add(filter,0,4);
   AddTab("文件变化",files);AddTab("目录变化",dirs);AddTab("当前大文件",largest);AddTab("覆盖与跳过",gaps);AddTab("空间分布 / 目录树",overview);tabs.Dock=DockStyle.Fill;layout.Controls.Add(tabs,0,5);
   overview.FilterPath=delegate(string p){extension.SelectedIndex=0;kind.SelectedIndex=0;search.Text=p.TrimEnd('\\')+"\\";tabs.SelectedIndex=0;};
   overview.FilterExtension=delegate(string ext){extension.SelectedItem=ext;kind.SelectedIndex=0;tabs.SelectedIndex=2;};
   overview.OpenPath=delegate(string p){LocatePath(p);};
   progress.Dock=DockStyle.Fill;progress.Text="就绪 · 文件大小是逻辑大小，不能直接等同于实际磁盘占用。";progress.ForeColor=Color.DimGray;layout.Controls.Add(progress,0,6);
   foreach(var grid in new[]{files,dirs,largest}) {
    grid.CellDoubleClick+=delegate(object sender,DataGridViewCellEventArgs e){if(e.RowIndex>=0) Locate((DataGridView)sender);};
    var menu=new ContextMenuStrip();menu.Items.Add("定位到资源管理器",null,delegate {Locate(grid);});
    menu.Items.Add("复制路径",null,delegate {var c=Selected(grid);if(c!=null)Clipboard.SetText(c.Path);});grid.ContextMenuStrip=menu;
    grid.CellMouseDown+=delegate(object sender,DataGridViewCellMouseEventArgs e){if(e.RowIndex>=0 && e.Button==MouseButtons.Right){grid.ClearSelection();grid.Rows[e.RowIndex].Selected=true;grid.CurrentCell=grid.Rows[e.RowIndex].Cells[0];}};
    grid.CellFormatting+=FormatCell;grid.ColumnHeaderMouseClick+=SortColumn;
   }
   gaps.CellDoubleClick+=delegate(object sender,DataGridViewCellEventArgs e){if(e.RowIndex>=0){var row=gaps.Rows[e.RowIndex].DataBoundItem as GapRow;if(row!=null)LocatePath(row.Path);}};
   search.TextChanged+=delegate {RefreshViews();};kind.SelectedIndexChanged+=delegate {RefreshViews();};extension.SelectedIndexChanged+=delegate {if(!loadingFilters)RefreshViews();};
   FormClosing+=delegate(object sender,FormClosingEventArgs e){if(busy){e.Cancel=true;if(cancel!=null)cancel.Cancel();MessageBox.Show("正在停止任务，请稍候再关闭窗口。");}};
   RefreshHistory();
  }
  static DataGridView Grid() {
   return new DataGridView {Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoGenerateColumns=true,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,BackgroundColor=Color.White,BorderStyle=BorderStyle.None,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false};
  }
  Button Button(string text,EventHandler click) {var b=new Button {Text=text,AutoSize=true,Height=30,FlatStyle=FlatStyle.Flat,Margin=new Padding(5,0,3,3)};b.Click+=click;return b;}
  void AddTab(string text,Control c) {var p=new TabPage(text);p.Controls.Add(c);tabs.TabPages.Add(p);}
  void SetBusy(bool value) {busy=value;scan.Enabled=compare.Enabled=!value;stop.Enabled=value;root.Enabled=!value;baseline.Enabled=target.Enabled=!value;}
  async Task Scan() {
   SetBusy(true);cancel=new CancellationTokenSource();progress.Text="准备扫描…";
   try {
    string path=root.Text;
    var report=new Progress<Tuple<int,string>>(p=>progress.Text="已扫描 "+p.Item1.ToString("N0")+" 项 · "+p.Item2);
    var c=cancel.Token;
    Snapshot s=await Task.Run(()=>Engine.Scan(path,data,c,(n,p)=>((IProgress<Tuple<int,string>>)report).Report(Tuple.Create(n,p))));
    // Scan output directory is excluded, and snapshots are created only after a completed scan.
    string label=Path.GetFileName(s.Root.TrimEnd('\\'));if(string.IsNullOrEmpty(label))label=s.Root;
    foreach(char invalid in Path.GetInvalidFileNameChars())label=label.Replace(invalid,'_');
    if(label.Length>30)label=label.Substring(0,30);
    string name=DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"_"+label+"_"+Guid.NewGuid().ToString("N").Substring(0,6)+".snapshot.gz";
    progress.Text="保存压缩快照，查找上次同目录扫描…";
    Snapshot old=null;string oldPath=null;
    await Task.Run(()=>{
     foreach(string f in Directory.GetFiles(data,"*.snapshot.gz").OrderByDescending(f=>f)) {
      try {var candidate=Engine.Load(f);if(candidate.Machine==s.Machine && candidate.Volume==s.Volume && Engine.Paths.Equals(candidate.Root,s.Root)){old=candidate;oldPath=f;break;}}catch{}
     }
     Engine.Save(s,Path.Combine(data,name));
    });
    current=s;previous=old;changes=old==null?new List<Change>():await Task.Run(()=>Engine.Compare(old,s));
    RefreshHistory();SelectPath(target,Path.Combine(data,name));if(oldPath!=null)SelectPath(baseline,oldPath);
    RenderSummary();RefreshViews();progress.Text="扫描完成 · 双击条目可定位目录；CSV 导出包含筛选后的全部条目。";
   }catch(OperationCanceledException){progress.Text="扫描已取消，本次未保存快照。";}
   catch(Exception ex){Error(ex);}
   finally {SetBusy(false);cancel.Dispose();cancel=null;}
  }
  class HistoryItem {public string File;public override string ToString(){return Path.GetFileName(File).Replace(".snapshot.gz","");}}
  void RefreshHistory() {
   baseline.Items.Clear();target.Items.Clear();
   foreach(string f in Directory.GetFiles(data,"*.snapshot.gz").OrderByDescending(f=>f)) {baseline.Items.Add(new HistoryItem {File=f});target.Items.Add(new HistoryItem {File=f});}
   if(target.Items.Count>0)target.SelectedIndex=0;if(baseline.Items.Count>0)baseline.SelectedIndex=Math.Min(1,baseline.Items.Count-1);
  }
  void SelectPath(ComboBox box,string path){for(int i=0;i<box.Items.Count;i++)if(((HistoryItem)box.Items[i]).File==path){box.SelectedIndex=i;break;}}
  async Task LoadSelection() {
   var a=baseline.SelectedItem as HistoryItem;var b=target.SelectedItem as HistoryItem;
   if(a==null || b==null){MessageBox.Show("请先完成一次扫描。");return;}
   SetBusy(true);progress.Text="正在加载快照并计算差异…";
   try {
    Snapshot x=null,y=null;List<Change> rows=null;
    await Task.Run(()=>{x=Engine.Load(a.File);y=Engine.Paths.Equals(a.File,b.File)?x:Engine.Load(b.File);rows=Engine.Compare(x,y);});
    previous=x;current=y;root.Text=current.Root;changes=rows;RenderSummary();RefreshViews();progress.Text="快照已加载 · 对比方向：基准 → 对比快照";
   }catch(Exception ex){Error(ex);}finally {SetBusy(false);}
  }
  void RenderSummary() {
   if(current==null)return;
   if(!object.ReferenceEquals(overviewSnapshot,current)) {
    overview.SetSnapshot(current);overviewSnapshot=current;
    loadingFilters=true;try{extension.Items.Clear();extension.Items.Add("所有类型");foreach(var type in Overview.Summarize(current.Entries).OrderBy(t=>t.Extension))extension.Items.Add(type.Extension);extension.SelectedIndex=0;}finally{loadingFilters=false;}
   }
   string free=current.TotalBytes>0?Engine.Size(current.FreeBytes):"未能读取";
   headline.Text="整盘剩余 "+free+(previous==null?"   |   已建立基准":"   |   剩余空间变化 "+(current.FreeBytes-previous.FreeBytes>=0?"+":"")+Engine.Size(current.FreeBytes-previous.FreeBytes))+"   |   变化文件 "+changes.Count(c=>!c.Directory).ToString("N0");
   detail.Text="本次 "+current.FinishedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")+(previous==null?"":"；基准 "+previous.FinishedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"))+"；文件 "+current.Entries.Count(e=>!e.Directory).ToString("N0")+"；跳过/失败 "+current.Gaps.Count.ToString("N0")+"。\n目录包含子目录，不能累加各行；权限不足、硬链接、压缩、分页文件和还原点会影响与实际占用的对应关系。";
  }
  IEnumerable<Change> Filter(IEnumerable<Change> source,bool statusFilter=true) {
   string text=search.Text;string status=(string)kind.SelectedItem;
   string ext=(string)extension.SelectedItem;
   return source.Where(c=>(string.IsNullOrEmpty(text)||c.Path.IndexOf(text,StringComparison.OrdinalIgnoreCase)>=0)&&(!statusFilter||status=="全部"||status==null||c.Status==status)&&(c.Directory||ext==null||ext=="所有类型"||Overview.Extension(c.Path)==ext));
  }
  void RefreshViews() {
   Show(files,Filter(changes.Where(c=>!c.Directory)));Show(dirs,Filter(changes.Where(c=>c.Directory)));
   if(current!=null) {
    Show(largest,Filter(current.Entries.Where(e=>!e.Directory).OrderByDescending(e=>e.Size).Select(e=>new Change {Status="当前文件",Path=e.Path,After=e.Size} ),false));
    gaps.DataSource=current.Gaps.Where(g=>string.IsNullOrEmpty(search.Text)||g.Path.IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)>=0).Select(g=>new GapRow {Path=g.Path,Reason=g.Reason}).Take(10000).ToList();
    if(gaps.Columns.Count>0){gaps.Columns["Path"].HeaderText="路径";gaps.Columns["Reason"].HeaderText="原因";}
   }
  }
  class GapRow { public string Path {get;set;} public string Reason {get;set;} }
  void Show(DataGridView grid,IEnumerable<Change> source) {
   var all=source.ToList();shown[grid]=all;grid.DataSource=all.Take(10000).ToList();
   string[] names={"Status","Before","After","Delta","Path","Directory"};string[] labels={"状态","之前大小","现在大小","变化","完整路径","目录"};
   for(int i=0;i<names.Length;i++){var col=grid.Columns[names[i]];if(col==null)continue;col.HeaderText=labels[i];col.SortMode=DataGridViewColumnSortMode.Programmatic;col.Visible=names[i]!="Directory";col.FillWeight=names[i]=="Path"?370:85;}
   grid.Tag=all.Count;
   int tabIndex=grid==files?0:grid==dirs?1:2;
   string label=grid==files?"文件变化":grid==dirs?"目录变化":"当前大文件";
   tabs.TabPages[tabIndex].Text=label+" ("+all.Count.ToString("N0")+(all.Count>10000?" · 显示前 10,000":"")+")";
  }
  void FormatCell(object sender,DataGridViewCellFormattingEventArgs e) {
   var grid=(DataGridView)sender;if(e.RowIndex<0)return;
   string name=grid.Columns[e.ColumnIndex].DataPropertyName;
   if((name=="Before"||name=="After"||name=="Delta") && e.Value is long) {long n=(long)e.Value;e.Value=(name=="Delta" && n>0?"+":"")+Engine.Size(n);e.FormattingApplied=true;if(name=="Delta")e.CellStyle.ForeColor=n>0?Color.FromArgb(175,64,40):Color.FromArgb(14,116,123);}
  }
  string sortName="";bool descending=true;
  void SortColumn(object sender,DataGridViewCellMouseEventArgs e) {
   var g=(DataGridView)sender;List<Change> all;if(!shown.TryGetValue(g,out all))return;
   string name=g.Columns[e.ColumnIndex].DataPropertyName;descending=name==sortName?!descending:true;sortName=name;
   Func<Change,object> key=c=>name=="Status"?(object)c.Status:name=="Path"?(object)c.Path:name=="Before"?(object)c.Before:name=="After"?(object)c.After:(object)c.Delta;
   var ordered=(descending?all.OrderByDescending(key):all.OrderBy(key)).ToList();shown[g]=ordered;g.DataSource=ordered.Take(10000).ToList();
   foreach(DataGridViewColumn col in g.Columns)col.HeaderCell.SortGlyphDirection=SortOrder.None;g.Columns[e.ColumnIndex].HeaderCell.SortGlyphDirection=descending?SortOrder.Descending:SortOrder.Ascending;
  }
  Change Selected(DataGridView g) {return g.CurrentRow==null?null:g.CurrentRow.DataBoundItem as Change;}
  void Locate(DataGridView grid) {
   var c=Selected(grid);if(c==null)return;
   LocatePath(c.Path);
  }
  void LocatePath(string original) {
   try {
    string path=original;
    if(File.Exists(path)) {Process.Start(new ProcessStartInfo("explorer.exe","/select,\""+path+"\""){UseShellExecute=true});return;}
    while(!string.IsNullOrEmpty(path) && !Directory.Exists(path))path=Engine.Parent(path);
    if(!string.IsNullOrEmpty(path))OpenFolder(path);else MessageBox.Show("所在磁盘或目录已不存在。");
   }catch(Exception ex){Error(ex);}
  }
  void OpenFolder(string path){try {Process.Start(new ProcessStartInfo("explorer.exe","\""+path+"\""){UseShellExecute=true});}catch(Exception ex){Error(ex);}}
  void Export() {
   var g=tabs.SelectedTab.Controls[0] as DataGridView;List<Change> rows;
   if(g==null || !shown.TryGetValue(g,out rows)){MessageBox.Show("请在文件变化、目录变化或大文件页导出。");return;}
   using(var d=new SaveFileDialog {Filter="CSV 报告|*.csv",FileName="DiskDelta-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".csv"})if(d.ShowDialog()==DialogResult.OK)try{Engine.Export(rows,d.FileName);progress.Text="已导出 "+rows.Count.ToString("N0")+" 条记录："+d.FileName;}catch(Exception ex){Error(ex);}
  }
  void Admin() {
   if(busy){MessageBox.Show("请先等待当前任务结束。");return;}
   if(new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)){MessageBox.Show("当前已是管理员权限；部分系统目录仍可能不可访问。");return;}
   try {Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--data \""+data+"\""){UseShellExecute=true,Verb="runas"});Close();}catch(Exception ex){Error(ex);}
  }
  void Help() {
   MessageBox.Show("1. 将 EXE 放在空间充足的磁盘或 U 盘，选择扫描位置。\n2. 第一次建立基准；以后同位置扫描自动与最近快照对比。\n3. 可从下拉框选择历史，双击文件可定位，支持路径筛选、数值排序和 CSV 导出。界面最多显示 10,000 条，导出包含全部筛选结果。\n\n本工具不删除、不迁移文件、不联网。扫描会读取元数据，并在 Data 写入快照。快照包含私人文件路径，请勿公开上传。\n\n新增/删除也可能是重命名或移动；“修改”依据大小和时间，不读取内容校验。运行中的文件可能继续变化，快照不是卷影副本。\n\n跳过目录联接、符号链接和云占位文件，以免重复计算或下载云端内容。覆盖不全的大小仅供参考；建议两次都使用相同权限。\n\n文件逻辑大小与实际占用不同：硬链接可能重复统计，系统保留空间、还原点等也可能未被枚举。磁盘剩余空间变化是整盘指标，即使只扫描一个文件夹。\n\n历史位置："+data,"DiskDelta 使用说明",MessageBoxButtons.OK,MessageBoxIcon.Information);
  }
  void Error(Exception ex){progress.Text="操作未完成："+ex.Message;MessageBox.Show(ex.Message,"DiskDelta",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
  protected override bool ProcessCmdKey(ref Message msg,Keys keyData) {
   if(keyData==(Keys.Control|Keys.F)){search.Focus();search.SelectAll();return true;}
   if(keyData==Keys.Escape && cancel!=null){cancel.Cancel();return true;}
   return base.ProcessCmdKey(ref msg,keyData);
  }
 }
}
