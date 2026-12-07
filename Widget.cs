using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Windows.Shell;
using System.Windows.Media.Imaging;
using System.Globalization;

class PromptRow { public string Prompt; public DateTime Time; public long Input, Cached, Output; public bool HasTokens; public Dictionary<string,object> FirstLimits, LastLimits; }
class Snapshot { public DateTime Time; public Dictionary<string,object> Limits; public List<PromptRow> Rows = new List<PromptRow>(); }
class Reader {
 public static Dictionary<string,object> Obj(object o) { return o as Dictionary<string,object>; }
 public static object Get(Dictionary<string,object> d,string k) { return d!=null && d.ContainsKey(k)?d[k]:null; }
 public static long Num(Dictionary<string,object> d,string k) { return Convert.ToInt64(Get(d,k)??0); }
 public static Snapshot Read(string root) {
  var result=new Snapshot(); if(!Directory.Exists(root)) return result;
  var json=new JavaScriptSerializer {MaxJsonLength=int.MaxValue};
  foreach(var f in new DirectoryInfo(root).EnumerateFiles("*.jsonl",SearchOption.AllDirectories).OrderByDescending(x=>x.LastWriteTimeUtc).Take(24)) {
   PromptRow row=null; long previousIn=0,previousCached=0,previousOut=0;
   try { using(var stream=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) using(var reader=new StreamReader(stream)) {
    string line; while((line=reader.ReadLine())!=null) { try {
     var e=json.Deserialize<Dictionary<string,object>>(line); var eventType=Get(e,"type") as string;
     if(eventType=="session_meta") { var meta=Obj(Get(e,"payload")); if(Obj(Get(meta,"source"))!=null) break; }
     if(eventType=="response_item") {
      var message=Obj(Get(e,"payload"));
      if(Convert.ToString(Get(message,"role"))=="user") {
       var parts=Get(message,"content") as System.Collections.IEnumerable;var texts=new List<string>();
       if(parts!=null) foreach(var part in parts) {var block=Obj(part);var t=Get(block,"text") as string;if(t!=null)texts.Add(t);}
       string prompt=string.Join("\n",texts);DateTime pt;
       if(prompt.Length>0&&!prompt.StartsWith("# AGENTS.md instructions")&&!prompt.StartsWith("<environment_context>")&&DateTime.TryParse(Convert.ToString(Get(e,"timestamp")),null,System.Globalization.DateTimeStyles.AdjustToUniversal,out pt)) {row=new PromptRow {Prompt=prompt,Time=pt};result.Rows.Add(row);}
      }
      continue;
     }
     if(eventType!="event_msg") continue;
     var p=Obj(Get(e,"payload")); var type=Get(p,"type") as string; DateTime time; if(!DateTime.TryParse(Convert.ToString(Get(e,"timestamp")),null,System.Globalization.DateTimeStyles.AdjustToUniversal,out time)) continue;
     if(type=="user_message") {var prompt=Convert.ToString(Get(p,"message"));if(row==null||row.Prompt!=prompt){ row=new PromptRow {Prompt=prompt,Time=time}; result.Rows.Add(row); }}
     if(type!="token_count") continue;
     var limits=Obj(Get(p,"rate_limits")); var id=Convert.ToString(Get(limits,"limit_id"));
     if(row!=null && limits!=null && (id=="codex"||id=="")) {if(row.FirstLimits==null)row.FirstLimits=limits;row.LastLimits=limits;}
     if(limits!=null && (id=="codex"||id=="") && time>result.Time && Get(limits,"primary")!=null) { result.Time=time;result.Limits=limits; }
     var total=Obj(Get(Obj(Get(p,"info")),"total_token_usage")); if(total==null) continue;
     long i=Num(total,"input_tokens"),c=Num(total,"cached_input_tokens"),o=Num(total,"output_tokens");
     if(row!=null) {row.Input+=Math.Max(0,i-previousIn);row.Cached+=Math.Max(0,c-previousCached);row.Output+=Math.Max(0,o-previousOut);row.HasTokens=true;}
     previousIn=i;previousCached=c;previousOut=o;
    } catch {} }
   }} catch(IOException) {} catch(UnauthorizedAccessException) {}
  }
  result.Rows=result.Rows.OrderByDescending(x=>x.Time).Take(20).ToList(); return result;
 }
}
class Widget : Window {
 static string UsageDelta(PromptRow row,string window) {
  var first=Reader.Obj(Reader.Get(row.FirstLimits,window));var last=Reader.Obj(Reader.Get(row.LastLimits,window));
  if(first==null||last==null||Reader.Num(first,"resets_at")!=Reader.Num(last,"resets_at"))return "n/a";
  double delta=Convert.ToDouble(Reader.Get(last,"used_percent"))-Convert.ToDouble(Reader.Get(first,"used_percent"));
  return delta<0?"n/a":delta.ToString("0.#")+" pp";
 }
 [DllImport("shell32.dll")] static extern int SetCurrentProcessExplicitAppUserModelID(string id);
 StackPanel content=new StackPanel(); StackPanel details=new StackPanel(); TextBlock status; bool detailed,busy; Snapshot snapshot; DispatcherTimer timer;
 string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CodexUsageWidget","settings.txt");
 string sessions=Path.Combine(Environment.GetEnvironmentVariable("CODEX_HOME")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex"),"sessions");
 static Brush B(string c) {return new SolidColorBrush((Color)ColorConverter.ConvertFromString(c));}
 TextBlock Text(string s,double size,string color) {return new TextBlock {Text=s,FontSize=size,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,3)};}
 Button Button(string label,Action action) { var b=new Button {Content=label,Padding=new Thickness(10,5,10,5),Margin=new Thickness(0,4,8,4),Background=B("#414141"),Foreground=Brushes.White,BorderThickness=new Thickness(0)}; b.Click+=(s,e)=>action();return b; }
 public Widget() {
  Title="Codex Usage";Width=220;Height=190;MinWidth=220;MinHeight=170;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;Foreground=Brushes.White;FontFamily=new FontFamily("Segoe UI");
  TaskbarItemInfo=new TaskbarItemInfo();
  try { var saved=File.ReadAllLines(config);Topmost=saved.Contains("topmost"); } catch {}
  Left=Math.Max(0,SystemParameters.WorkArea.Right-Width-18);Top=Math.Max(0,SystemParameters.WorkArea.Bottom-Height-18);
  var scroll=new ScrollViewer {VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=content};content.Margin=new Thickness(12,8,12,10);
  var frame=new Border {Background=B("#292929"),CornerRadius=new CornerRadius(14),BorderBrush=B("#505050"),BorderThickness=new Thickness(1),Child=scroll};Content=frame;
  frame.PreviewMouseLeftButtonDown+=(s,e)=>{
   var node=e.OriginalSource as DependencyObject;
   while(node!=null && node!=frame) {
    if(node is System.Windows.Controls.Primitives.ButtonBase || node is System.Windows.Controls.Primitives.ScrollBar || node is System.Windows.Controls.Primitives.Thumb) return;
    var visual=node as Visual; node=visual!=null?VisualTreeHelper.GetParent(visual):LogicalTreeHelper.GetParent(node);
   }
   if(e.ButtonState==System.Windows.Input.MouseButtonState.Pressed) DragMove();
  };
  var menu=new ContextMenu {Background=B("#292929"),Foreground=Brushes.White};
  Action<string,Action> item=(label,action)=>{var m=new MenuItem {Header=label};m.Click+=(s,e)=>action();menu.Items.Add(m);};
  item("Simple / detailed",()=>{detailed=!detailed;Render();});item("Refresh usage",Refresh);
  var startupItem=new MenuItem {Header="Start with Windows",IsCheckable=true};startupItem.Click+=(s,e)=>SetStartup(startupItem.IsChecked);menu.Items.Add(startupItem);
  var topItem=new MenuItem {Header="Keep on top",IsCheckable=true};topItem.Click+=(s,e)=>{Topmost=topItem.IsChecked;Save();};menu.Items.Add(topItem);
  item("Minimise to taskbar",()=>WindowState=WindowState.Minimized);item("Quit",Close);
  menu.Opened+=(s,e)=>{startupItem.IsChecked=Startup();topItem.IsChecked=Topmost;};ContextMenu=menu;
  Closed+=(s,e)=>Save();Loaded+=(s,e)=>Refresh();timer=new DispatcherTimer {Interval=TimeSpan.FromSeconds(30)};timer.Tick+=(s,e)=>Refresh();timer.Start();
 }
 void Save() { try {Directory.CreateDirectory(Path.GetDirectoryName(config));File.WriteAllLines(config,new[]{detailed?"detailed":"simple",Topmost?"topmost":"normal"});} catch {} }
 bool Startup() { using(var k=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) return k!=null && k.GetValue("CodexUsageWidget")!=null; }
 void SetStartup(bool on) {try {using(var k=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) {if(on) k.SetValue("CodexUsageWidget","\""+System.Reflection.Assembly.GetExecutingAssembly().Location+"\"");else k.DeleteValue("CodexUsageWidget",false);}}catch(Exception e){MessageBox.Show(e.Message,"Startup setting");}}
 void Render() {
  UpdateTaskbar();
  if(detailed) {Width=300;Height=500;Left=Math.Min(Left,SystemParameters.WorkArea.Right-Width-12);Top=Math.Min(Top,SystemParameters.WorkArea.Bottom-Height-12);RenderDetailed();return;}
  Width=220;Height=230;
  if(Top+Height>SystemParameters.WorkArea.Bottom)Top=Math.Max(0,SystemParameters.WorkArea.Bottom-Height-18);
  content.Children.Clear();
  var header=new DockPanel();var more=Button("⋯",()=>{ContextMenu.PlacementTarget=this;ContextMenu.IsOpen=true;});more.Padding=new Thickness(5,0,5,0);more.Margin=new Thickness(0);DockPanel.SetDock(more,Dock.Right);header.Children.Add(more);header.Children.Add(Text("CODEX · LEFT",10,"#92A5BC"));content.Children.Add(header);
  var primary=Reader.Obj(Reader.Get(snapshot==null?null:snapshot.Limits,"primary"));
  content.Children.Add(Text(primary==null?"—":Remaining(primary).ToString("0.#")+"%",44,"#7DE3C1"));
  CompactBar(primary);
  var weekly=Reader.Obj(Reader.Get(snapshot==null?null:snapshot.Limits,"secondary"));
  content.Children.Add(Text("5h remaining   ·   Week "+(weekly==null?"—":Remaining(weekly).ToString("0.#")+"%"),11,"#C5D2E3"));
  CompactBar(weekly);
  content.Children.Add(Text("5h reset: " + ResetLabel(primary),10,"#FFFFFF"));
  content.Children.Add(Text("Week reset: " + ResetLabel(weekly),10,"#FFFFFF"));
  string update=snapshot==null||snapshot.Time==DateTime.MinValue?"Waiting for Codex": "Updated "+snapshot.Time.ToLocalTime().ToString("h:mm tt");
  bool expired=primary!=null&&new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(Reader.Num(primary,"resets_at"))<DateTime.UtcNow;
  content.Children.Add(Text(expired?"Reset passed · snapshot pending":update+" · drag to move",9,"#92A5BC"));
 }
 static double Remaining(Dictionary<string,object> d) {return Math.Max(0,Math.Min(100,100-Convert.ToDouble(Reader.Get(d,"used_percent")??0)));}
 static string ResetLabel(Dictionary<string,object> d) {
  if(d==null || Reader.Get(d,"resets_at")==null || Reader.Num(d,"resets_at")<=0) return "Unavailable";
  try {
   var reset=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(Reader.Num(d,"resets_at"));
   return reset<=DateTime.UtcNow ? "Passed · awaiting update" : reset.ToLocalTime().ToString("ddd dd MMM, h:mm tt");
  } catch(ArgumentOutOfRangeException) {return "Unavailable";}
 }
 void CompactBar(Dictionary<string,object> d) {content.Children.Add(new ProgressBar {Minimum=0,Maximum=100,Value=d==null?0:Remaining(d),Height=5,Foreground=Brushes.White,Background=B("#484848"),BorderThickness=new Thickness(0),Margin=new Thickness(0,2,0,2)});}
 void UpdateTaskbar() {
  var primary=Reader.Obj(Reader.Get(snapshot==null?null:snapshot.Limits,"primary"));double left=primary==null?0:Remaining(primary);
  bool expired=primary!=null&&new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(Reader.Num(primary,"resets_at"))<DateTime.UtcNow;
  string number=primary==null?"?":Math.Floor(left).ToString("0");
  Title=primary==null?"Codex · waiting":left.ToString("0.#")+"% left · Codex"+(expired?" · last snapshot":"");
  var visual=new DrawingVisual();using(var dc=visual.RenderOpen()) {
   dc.DrawRoundedRectangle(B("#292929"),null,new Rect(0,0,64,64),10,10);
   var text=new FormattedText(number,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI Bold"),number.Length>2?30:38,Brushes.White,1.0);
   dc.DrawText(text,new Point((64-text.Width)/2,0));
   var caption=new FormattedText("% LEFT",CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),12,Brushes.White,1.0);dc.DrawText(caption,new Point((64-caption.Width)/2,43));
  }
  var bitmap=new RenderTargetBitmap(64,64,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);bitmap.Freeze();Icon=bitmap;
  TaskbarItemInfo.Description=Title;TaskbarItemInfo.ProgressState=primary==null||expired?TaskbarItemProgressState.None:TaskbarItemProgressState.Normal;TaskbarItemInfo.ProgressValue=left/100;
 }
 void RenderDetailed() {
  content.Children.Clear();content.Children.Add(Text("CODEX  /  AVAILABLE CAPACITY",12,"#92A5BC"));
  var actions=new WrapPanel();actions.Children.Add(Button(detailed?"Simple view":"Detailed view",()=>{detailed=!detailed;Save();Render();}));actions.Children.Add(Button("Refresh",Refresh));content.Children.Add(actions);
  if(snapshot==null||snapshot.Limits==null) content.Children.Add(Text("Waiting for usage data",30,"#F2F6FF"));
  else { Card("primary","CURRENT WINDOW");Card("secondary","WEEKLY WINDOW"); }
  status=Text(snapshot!=null&&snapshot.Time!=DateTime.MinValue?"Latest Codex snapshot: "+snapshot.Time.ToLocalTime().ToString("dd MMM, h:mm:ss tt"):"Open a Codex chat to record a usage snapshot.",11,"#92A5BC");content.Children.Add(status);
  var startup=new CheckBox {Content="Start when I sign in to Windows",Foreground=Brushes.White,IsChecked=Startup(),Margin=new Thickness(0,6,0,3)};startup.Click+=(s,e)=>SetStartup(startup.IsChecked==true);content.Children.Add(startup);
  var top=new CheckBox {Content="Keep widget on top",Foreground=Brushes.White,IsChecked=Topmost,Margin=new Thickness(0,3,0,5)};top.Click+=(s,e)=>{Topmost=top.IsChecked==true;Save();};content.Children.Add(top);
  if(detailed) {
   content.Children.Add(Text("RECENT PROMPTS",13,"#92A5BC"));content.Children.Add(Text("Usage = observed account-wide change between first/last snapshots during each prompt (percentage points). May include other chats and omit early work; 0 can reflect rounding. n/a = missing data or reset. Cached tokens are included in input.",11,"#92A5BC"));
   foreach(var r in snapshot.Rows) {var panel=new StackPanel {Margin=new Thickness(12)};panel.Children.Add(Text(r.Time.ToLocalTime().ToString("dd MMM, h:mm tt"),11,"#92A5BC"));var label=r.Prompt??"Prompt"; panel.Children.Add(Text(label.Length>110?label.Substring(0,110)+"…":label,13,"#F2F6FF"));panel.Children.Add(Text(r.HasTokens?(r.Input+r.Output).ToString("N0")+" tokens":"Awaiting token data",18,"#7DE3C1"));panel.Children.Add(Text("Usage observed: "+UsageDelta(r,"primary")+" (5h) / "+UsageDelta(r,"secondary")+" (week)",12,"#F4B76A"));panel.Children.Add(Text("Input "+r.Input.ToString("N0")+"  ·  Cached "+r.Cached.ToString("N0")+"  ·  Output "+r.Output.ToString("N0"),11,"#92A5BC"));content.Children.Add(new Border {Background=B("#333333"),CornerRadius=new CornerRadius(10),Margin=new Thickness(0,6,0,0),Child=panel});}
   content.Children.Add(Text("Local files only • refreshes every 30 seconds • no credentials required. Account limits are the last reported snapshot; cloud-only prompts are unavailable.",11,"#92A5BC"));
  }
  Height=500;
 }
 void Card(string key,string title) {
  var d=Reader.Obj(Reader.Get(snapshot.Limits,key));if(d==null)return;
  double left=Math.Max(0,Math.Min(100,100-Convert.ToDouble(Reader.Get(d,"used_percent")??0)));
  DateTime reset=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(Reader.Num(d,"resets_at"));bool expired=reset<DateTime.UtcNow;
  var panel=new StackPanel {Margin=new Thickness(10)};long mins=Reader.Num(d,"window_minutes");panel.Children.Add(Text(title+"  ·  "+(mins<1440?(mins/60.0).ToString("0.#")+" HOURS":(mins/1440)+" DAYS"),11,"#92A5BC"));
  panel.Children.Add(Text(left.ToString("0.#")+"%",key=="primary"?48:30,expired?"#92A5BC":"#7DE3C1"));panel.Children.Add(Text(expired?"left at last snapshot · refresh pending":"remaining",13,"#C5D2E3"));
  panel.Children.Add(new ProgressBar {Minimum=0,Maximum=100,Value=left,Height=7,Foreground=Brushes.White,Background=B("#484848"),BorderThickness=new Thickness(0),Margin=new Thickness(0,5,0,4)});
  panel.Children.Add(Text((expired?"Reset passed · waiting for Codex":"Resets "+reset.ToLocalTime().ToString("ddd dd MMM, h:mm tt")),11,"#92A5BC"));
  content.Children.Add(new Border {Background=B("#333333"),CornerRadius=new CornerRadius(12),Margin=new Thickness(0,8,0,0),Child=panel});
 }
 async void Refresh() {if(busy)return;busy=true;try {var data=await Task.Run(()=>Reader.Read(sessions));snapshot=data;Render();}catch(Exception e){if(status!=null)status.Text="Could not read usage: "+e.Message;}finally{busy=false;}}
 [STAThread] public static void Main(string[] args) {
  if(args.Contains("--check")) {var s=Reader.Read(Path.Combine(Environment.GetEnvironmentVariable("CODEX_HOME")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex"),"sessions"));File.WriteAllText("check-result.txt","Snapshot: "+s.Time.ToString("o")+"\nLimits present: "+(s.Limits!=null)+"\nPrompts: "+s.Rows.Count+"\nToken rows: "+s.Rows.Count(x=>x.HasTokens));return;}
  bool created;using(var mutex=new System.Threading.Mutex(true,"Local\\CodexUsageWidget",out created)) {if(!created)return;SetCurrentProcessExplicitAppUserModelID("Rexton.CodexUsageWidget");new Application().Run(new Widget());}
 }
}





