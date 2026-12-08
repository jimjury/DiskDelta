using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
namespace DiskDelta {
 public class TypeSummary {
  public string Extension {get;set;}
  public long Bytes {get;set;}
  public int Count {get;set;}
  public double Percent {get;set;}
 }
 public sealed class Overview : UserControl {
  Snapshot snapshot;
  Dictionary<string,List<Entry>> children;
  TreeView tree=new TreeView();
  TileMap map=new TileMap();
  DataGridView types=new DataGridView();
  Label location=new Label(),hint=new Label();
  string folder;
  ToolTip tooltip=new ToolTip();
  public Action<string> FilterPath,FilterExtension,OpenPath;
  public Overview() {
   Dock=DockStyle.Fill;BackColor=Color.White;
   var layout=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=3};
   layout.RowStyles.Add(new RowStyle(SizeType.Absolute,38));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,32));Controls.Add(layout);
   var top=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=5};top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,70));top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,70));top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,120));top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,110));
   top.Controls.Add(Btn("上一级",delegate {if(snapshot!=null && !Engine.Paths.Equals(folder,snapshot.Root))Navigate(Engine.Parent(folder));}),0,0);
   top.Controls.Add(Btn("回根目录",delegate {if(snapshot!=null)Navigate(snapshot.Root);}),1,0);
   location.AutoEllipsis=true;location.Dock=DockStyle.Fill;location.TextAlign=ContentAlignment.MiddleLeft;top.Controls.Add(location,2,0);
   top.Controls.Add(Btn("查看这里的变化",delegate {if(folder!=null && FilterPath!=null)FilterPath(folder);}),3,0);
   top.Controls.Add(Btn("资源管理器",delegate {if(folder!=null && OpenPath!=null)OpenPath(folder);}),4,0);layout.Controls.Add(top,0,0);
   var split=new SplitContainer {Size=new Size(1100,500),Dock=DockStyle.Fill,FixedPanel=FixedPanel.Panel1,SplitterDistance=300,Panel1MinSize=200,Panel2MinSize=300};
   tree.Dock=DockStyle.Fill;tree.HideSelection=false;tree.BorderStyle=BorderStyle.None;split.Panel1.Controls.Add(tree);
   var right=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=2};right.RowStyles.Add(new RowStyle(SizeType.Percent,60));right.RowStyles.Add(new RowStyle(SizeType.Percent,40));
   map.Dock=DockStyle.Fill;right.Controls.Add(map,0,0);
   types.Dock=DockStyle.Fill;types.ReadOnly=true;types.AllowUserToAddRows=false;types.AllowUserToDeleteRows=false;types.RowHeadersVisible=false;types.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;types.BackgroundColor=Color.White;types.BorderStyle=BorderStyle.None;types.SelectionMode=DataGridViewSelectionMode.FullRowSelect;types.MultiSelect=false;right.Controls.Add(types,0,1);split.Panel2.Controls.Add(right);layout.Controls.Add(split,0,1);
   hint.Dock=DockStyle.Fill;hint.Text="矩形面积表示当前大小 · 双击目录可深入 · 双击文件类型筛选大文件 · 覆盖不足时仅代表可见部分";hint.ForeColor=Color.DimGray;layout.Controls.Add(hint,0,2);
   tree.BeforeExpand+=delegate(object sender,TreeViewCancelEventArgs e){Populate(e.Node);};
   tree.AfterSelect+=delegate(object sender,TreeViewEventArgs e){if(e.Node.Tag is string)Navigate((string)e.Node.Tag);};
   map.ActivateEntry=delegate(Entry e){if(e.Directory)Navigate(e.Path);else if(OpenPath!=null)OpenPath(e.Path);};
   map.HoverEntry=delegate(Entry e){hint.Text=e==null?"双击目录深入；双击文件定位。矩形按逻辑大小展示，跳过内容未计入。":e.Path+"   ·   "+Engine.Size(e.Size);};
   types.CellFormatting+=delegate(object sender,DataGridViewCellFormattingEventArgs e){if(e.RowIndex<0)return;string prop=types.Columns[e.ColumnIndex].DataPropertyName;if(prop=="Bytes" && e.Value is long){e.Value=Engine.Size((long)e.Value);e.FormattingApplied=true;}if(prop=="Percent" && e.Value is double){e.Value=((double)e.Value).ToString("0.0")+"%";e.FormattingApplied=true;}};
   types.CellDoubleClick+=delegate(object sender,DataGridViewCellEventArgs e){if(e.RowIndex>=0 && FilterExtension!=null)FilterExtension(((TypeSummary)types.Rows[e.RowIndex].DataBoundItem).Extension);};
   types.ColumnHeaderMouseClick+=delegate(object sender,DataGridViewCellMouseEventArgs e){var list=types.DataSource as List<TypeSummary>;if(list==null)return;string name=types.Columns[e.ColumnIndex].DataPropertyName;Func<TypeSummary,object> key=x=>name=="Extension"?(object)x.Extension:name=="Count"?(object)x.Count:name=="Percent"?(object)x.Percent:(object)x.Bytes;bool asc=types.Columns[e.ColumnIndex].HeaderCell.SortGlyphDirection!=SortOrder.Ascending;types.DataSource=(asc?list.OrderBy(key):list.OrderByDescending(key)).ToList();ConfigureTypes();types.Columns[e.ColumnIndex].HeaderCell.SortGlyphDirection=asc?SortOrder.Ascending:SortOrder.Descending;};
  }
  Button Btn(string text,EventHandler fn){var b=new Button {Text=text,Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat,Margin=new Padding(3)};b.Click+=fn;return b;}
  public static string Extension(string path) {
   int slash=path.LastIndexOf('\\'),dot=path.LastIndexOf('.');
   return dot<=slash || dot==path.Length-1?"(无扩展名)":path.Substring(dot).ToLowerInvariant();
  }
  public static List<TypeSummary> Summarize(IEnumerable<Entry> entries) {
   var result=entries.Where(e=>!e.Directory).GroupBy(e=>Extension(e.Path)).Select(g=>new TypeSummary {Extension=g.Key,Bytes=g.Sum(e=>e.Size),Count=g.Count()}).OrderByDescending(t=>t.Bytes).ToList();
   double total=result.Sum(t=>(double)t.Bytes);foreach(var item in result)item.Percent=total>0?item.Bytes/total*100:0;return result;
  }
  public void SetSnapshot(Snapshot s) {
   snapshot=s;
   children=s.Entries.Where(e=>!Engine.Paths.Equals(e.Path,s.Root)).GroupBy(e=>Engine.Parent(e.Path),Engine.Paths).ToDictionary(g=>g.Key,g=>g.OrderByDescending(e=>e.Size).ToList(),Engine.Paths);
   tree.BeginUpdate();tree.Nodes.Clear();var root=new TreeNode(s.Root){Tag=s.Root};tree.Nodes.Add(root);root.Nodes.Add(new TreeNode("…"));Populate(root);root.Expand();tree.EndUpdate();
   Navigate(s.Root);
  }
  void Populate(TreeNode node) {
   if(node.Nodes.Count!=1 || node.Nodes[0].Tag!=null)return;
   node.Nodes.Clear();List<Entry> list;if(!children.TryGetValue((string)node.Tag,out list))return;
   foreach(var e in list.Where(x=>x.Directory)) {
    var n=new TreeNode(Path.GetFileName(e.Path)+"  ["+Engine.Size(e.Size)+"]"){Tag=e.Path,ToolTipText=e.Path};
    List<Entry> next;if(children.TryGetValue(e.Path,out next) && next.Any(x=>x.Directory))n.Nodes.Add(new TreeNode("…"));node.Nodes.Add(n);
   }
  }
  public void Navigate(string path) {
   if(snapshot==null || path==null || !Engine.Under(path,snapshot.Root))return;
   folder=path;location.Text=path;tooltip.SetToolTip(location,path);
   List<Entry> items;if(!children.TryGetValue(path,out items))items=new List<Entry>();map.SetEntries(items);
   types.DataSource=Summarize(snapshot.Entries.Where(e=>!e.Directory && Engine.Under(e.Path,path)));ConfigureTypes();
  }
  void ConfigureTypes() {
   string[] props={"Extension","Bytes","Count","Percent"};string[] labels={"文件类型（双击筛选）","总大小","文件数","占可见文件大小"};
   for(int i=0;i<props.Length;i++){types.Columns[props[i]].HeaderText=labels[i];types.Columns[props[i]].SortMode=DataGridViewColumnSortMode.Programmatic;}
  }
 }
 public sealed class TileMap : Control {
  sealed class Tile {public RectangleF Bounds;public Entry Entry;public Color Color;}
  List<Entry> entries=new List<Entry>();List<Tile> tiles=new List<Tile>();
  public Action<Entry> ActivateEntry,HoverEntry;
  Color[] colors={Color.FromArgb(14,116,123),Color.FromArgb(38,105,171),Color.FromArgb(118,83,168),Color.FromArgb(191,112,45),Color.FromArgb(67,134,103),Color.FromArgb(161,73,104)};
  public TileMap(){DoubleBuffered=true;BackColor=Color.FromArgb(235,240,245);SetStyle(ControlStyles.ResizeRedraw,true);}
  public void SetEntries(IEnumerable<Entry> source){entries=source.Where(e=>e.Size>0).OrderByDescending(e=>e.Size).ToList();Invalidate();}
  protected override void OnPaint(PaintEventArgs e) {
   base.OnPaint(e);tiles.Clear();if(entries.Count==0){TextRenderer.DrawText(e.Graphics,"当前目录没有可见的非空文件",Font,ClientRectangle,Color.DimGray,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);return;}
   var visible=entries.Take(23).ToList();if(entries.Count>23)visible.Add(new Entry {Path="其他 "+(entries.Count-23)+" 项（请用目录树查看）",Size=entries.Skip(23).Sum(x=>x.Size)});
   Split(visible,new RectangleF(2,2,Math.Max(1,Width-4),Math.Max(1,Height-4)),0);
   foreach(var t in tiles) {
    var b=t.Bounds;using(var brush=new SolidBrush(t.Color))e.Graphics.FillRectangle(brush,b);
    if(b.Width<45 || b.Height<30)continue;
    string name=Path.GetFileName(t.Entry.Path);if(string.IsNullOrEmpty(name))name=t.Entry.Path;
    Rectangle text=Rectangle.Round(b);text.Inflate(-6,-5);TextRenderer.DrawText(e.Graphics,name+"\n"+Engine.Size(t.Entry.Size),Font,text,Color.White,TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis);
   }
  }
  void Split(List<Entry> list,RectangleF rect,int color) {
   if(list.Count==0)return;
   if(list.Count==1){tiles.Add(new Tile {Entry=list[0],Bounds=new RectangleF(rect.X+1,rect.Y+1,Math.Max(0,rect.Width-2),Math.Max(0,rect.Height-2)),Color=colors[color%colors.Length]});return;}
   double total=list.Sum(e=>(double)e.Size),part=0;int at=0;
   while(at<list.Count-1 && part<total/2){part+=list[at].Size;at++;}
   float fraction=(float)(part/total);RectangleF a,b;
   if(rect.Width>=rect.Height){float w=rect.Width*fraction;a=new RectangleF(rect.X,rect.Y,w,rect.Height);b=new RectangleF(rect.X+w,rect.Y,rect.Width-w,rect.Height);}
   else {float h=rect.Height*fraction;a=new RectangleF(rect.X,rect.Y,rect.Width,h);b=new RectangleF(rect.X,rect.Y+h,rect.Width,rect.Height-h);}
   Split(list.Take(at).ToList(),a,color);Split(list.Skip(at).ToList(),b,color+at);
  }
  Entry Hit(Point p){var tile=tiles.FirstOrDefault(t=>t.Bounds.Contains(p));if(tile==null || !Path.IsPathRooted(tile.Entry.Path))return null;return tile.Entry;}
  protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);var entry=Hit(e.Location);Cursor=entry==null?Cursors.Default:Cursors.Hand;if(HoverEntry!=null)HoverEntry(entry);}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);if(HoverEntry!=null)HoverEntry(null);}
  protected override void OnMouseDoubleClick(MouseEventArgs e){base.OnMouseDoubleClick(e);var entry=Hit(e.Location);if(entry!=null && ActivateEntry!=null)ActivateEntry(entry);}
 }
}
