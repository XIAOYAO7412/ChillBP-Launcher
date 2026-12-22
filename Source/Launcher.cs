using System;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

partial class Launcher {
 Window win;ListBox list;
 bool busy,pending; int version;double angle=-.35;
 string blender=Importer.Setting(true),game=Importer.Setting(false),current="";
 Profile Chosen{get{return list.SelectedItem as Profile;}}
 T Get<T>(string id){return (T)win.FindName(id);}
 Button Btn(string id){return Get<Button>(id);}
 void Text(string id,string value){var t=Get<TextBlock>(id);t.Text=value;t.ToolTip=value;}
 void Say(string s){Text("status",s);}
 void Lock(bool on){
  busy=on;Get<Grid>("panel").IsEnabled=!on;Btn("play").IsEnabled=!on;
  var p=Get<ProgressBar>("progress");p.Visibility=on?Visibility.Visible:Visibility.Collapsed;p.IsIndeterminate=on;
 }
 void UpdateState(){
  Text("blender",blender==""?"请选择 blender.exe":blender);Text("game",game==""?"请选择 Chill With You.exe":game);
  current="";pending=false;
  string state="未找到游戏";
  try{
   if(File.Exists(Path.Combine(game,"Chill With You.exe"))){
    var avatar=Path.Combine(game,@"Chill With You_Data\ChillBP\current.cbp");
    state="游戏原版";
    if(File.Exists(avatar)){
     current=Setup.Fingerprint(File.ReadAllBytes(avatar));
     state=list.Items.Cast<Profile>().Any(x=>x.hash==current)?"已应用导入模型":"游戏已有外部模型";
    }
    var dll=Path.Combine(game,@"Chill With You_Data\Managed\ChillBP.dll");
    pending=File.Exists(avatar)&&(!File.Exists(dll)||!File.ReadAllBytes(dll).SequenceEqual(Setup.Payload("plugin")));
    if(pending)state="检测到其他构建";
    if(Setup.GameOpen(game))state+="   ·   游戏运行中";
   }
  }catch{state="请检查游戏目录";}
  Text("state",state);CheckSelection();
 }
 void CheckSelection(){
  bool empty=Chosen==null;
  Btn("apply").IsEnabled=Btn("left").IsEnabled=Btn("right").IsEnabled=!empty;
  Get<FrameworkElement>("emptyHint").Visibility=empty?Visibility.Visible:Visibility.Collapsed;
  if(empty){Text("stats","尚未导入模型");Text("motion","导入后可旋转预览");}
  Btn("apply").Content=Chosen!=null&&Chosen.hash==current?(pending?"应用当前版本":"已应用   ·   重新检查"):"应用选中模型";
 }
 async void Draw(){
  int id=++version;Profile item=Chosen;if(item==null)return;
  CheckSelection();
  double direction=angle;
  try{
   var pic=await Task.Run(()=>new Portrait(item.Read(),direction));
   if(id!=version)return;
   Get<Image>("face").Source=pic.image;Text("stats",pic.stats);Text("motion",pic.blink?"已包含眨眼形态   ·   静态预览":"未导出眨眼动作   ·   仍可使用身体动作");
  }catch(Exception ex){if(id==version){Say(ex.Message);Get<Image>("face").Source=null;Text("stats","无法预览");Text("motion","请重新导入");}}
 }
 void Rotate(double step){angle+=step;Draw();}
 void Pick(bool isBlender){
  string name=isBlender?"blender.exe":"Chill With You.exe";
  var dlg=new OpenFileDialog{Title="选择 "+name,Filter=name+"|"+name,CheckFileExists=true};
  if(dlg.ShowDialog(win)!=true)return;
  if(!String.Equals(Path.GetFileName(dlg.FileName),name,StringComparison.OrdinalIgnoreCase)){Say("请指定 "+name);return;}
  if(isBlender)blender=dlg.FileName;else game=Path.GetDirectoryName(dlg.FileName);
  UpdateState();
  try{File.WriteAllLines(Path.Combine(Importer.home,"paths.local.txt"),new[]{blender,game});Say("已在本机保存路径。");}
  catch{Say("无法保存路径，本次运行仍可使用。");}
 }
 void ChooseFile(){
  var dlg=new OpenFileDialog{Title="导入角色模型",Filter="Blender 模型|*.blend",CheckFileExists=true};

  if(dlg.ShowDialog(win)==true)Import(dlg.FileName);
 }
 async void Import(string path){
  if(busy)return;
  if(!File.Exists(blender))Pick(true);
  if(!File.Exists(blender))return;
  if(String.IsNullOrEmpty(game))Pick(false);
  if(String.IsNullOrEmpty(game))return;
  bool auto=Get<CheckBox>("auto").IsChecked==true;
  Lock(true);Say("正在通过 Blender 转换并检查骨骼、贴图和形态。请稍候…");
  bool added=false;
  try{
   var user=await Task.Run(()=>Importer.ConvertFile(blender,path,game));
   var same=list.Items.Cast<Profile>().FirstOrDefault(p=>p.hash==user.hash);
   list.Items.Insert(0,user);list.SelectedItem=user;list.ScrollIntoView(user);added=true;
   string note=same!=null?"转换结果与库中已有模型相同。":"模型已加入库。";
   if(auto&&!Setup.GameOpen(game)){
    Say("正在应用并核对游戏文件…");
    await Task.Run(()=>Setup.Run(game,user.Read(),false,false));
    Say(note+" 已应用，可以从 Steam 启动。");
   }else Say(note+(auto?" 退出游戏后点击「应用选中模型」。":" 已保留当前游戏外观。"));
  }catch(Exception ex){Say((added?"导入成功，未能应用。":"")+ex.Message);}
  finally{UpdateState();Lock(false);}
 }
 async void Apply(bool restore){
  var item=Chosen;if(busy||(!restore&&item==null))return;
  if(restore&&MessageBox.Show(win,"退出游戏后可还原游戏自带角色。模型库会保留，之后可重新应用。现在还原吗？","还原原版",MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
  Lock(true);Say("正在检查安装和备份…");
  try{
   await Task.Run(()=>Setup.Run(game,restore?null:item.Read(),restore,false));
   Say(restore?"已还原游戏原版，模型库已保留。":"已应用选中模型。进入房间后按 F8 可切换原版外观。");
  }catch(Exception ex){Say(ex.Message);}
  finally{UpdateState();Lock(false);}
 }
 void Play(){
  try{
   UpdateState();
   if(!File.Exists(Path.Combine(game,"Chill With You.exe"))){Say("请先指定游戏目录。");return;}
   if(Setup.GameOpen(game)){Say("游戏正在运行。更换模型前请先完全退出游戏。");return;}
   if(Chosen!=null&&(pending||current!=Chosen.hash)&&MessageBox.Show(win,"选中的模型或插件修复尚未应用。要按游戏当前已安装的外观启动吗？","启动游戏",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   Process.Start(new ProcessStartInfo("steam://rungameid/3548580"){UseShellExecute=true});
   Say("已向 Steam 发送启动请求。");
  }catch(Exception ex){Say(ex.Message);}
 }
 public Window Create(){
  using(var stream=new MemoryStream(Setup.Payload("Main.xaml")))win=(Window)XamlReader.Load(stream);
  win.Width=Math.Min(win.Width,SystemParameters.WorkArea.Width-12);
  win.Height=Math.Min(win.Height,SystemParameters.WorkArea.Height-12);
  list=Get<ListBox>("models");
  try{
   if(Directory.Exists(Importer.Library))foreach(var dir in Directory.GetDirectories(Importer.Library).OrderByDescending(p=>p)){
    if(!File.Exists(Path.Combine(dir,"profile.txt")))continue;
    try{list.Items.Add(Profile.Load(dir));}catch(IOException){}catch(IndexOutOfRangeException){}
   }
  }catch(Exception ex){MessageBox.Show(ex.Message);}
  Btn("chooseGame").Click+=(s,e)=>Pick(false);Btn("chooseBL").Click+=(s,e)=>Pick(true);
  Btn("feedback").Click+=(s,e)=>Feedback();
  Btn("import").Click+=(s,e)=>ChooseFile();
  Btn("apply").Click+=(s,e)=>Apply(false);Btn("restore").Click+=(s,e)=>Apply(true);
  Btn("left").Click+=(s,e)=>Rotate(-.42);Btn("right").Click+=(s,e)=>Rotate(.42);
  Btn("library").Click+=(s,e)=>{try{Directory.CreateDirectory(Importer.Library);Process.Start("explorer.exe",Importer.Quote(Importer.Library));}catch(Exception ex){Say(ex.Message);}};
  Btn("play").Click+=(s,e)=>Play();
  win.PreviewDragOver+=(s,e)=>{e.Effects=!busy&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
  win.Drop+=(s,e)=>{var paths=e.Data.GetData(DataFormats.FileDrop) as string[];if(paths!=null&&paths.Length==1)Import(paths[0]);else Say("请一次导入一个 .blend 文件。");};
  win.Closing+=(s,e)=>{if(busy){e.Cancel=true;Say("请等待当前任务完成再关闭窗口。");}};
  win.Activated+=(s,e)=>{if(!busy)UpdateState();};
  UpdateState();list.SelectedItem=list.Items.Cast<Profile>().FirstOrDefault(x=>x.hash==current)??list.Items.Cast<Profile>().FirstOrDefault();
  CheckSelection();
  list.SelectionChanged+=(s,e)=>{angle=-.35;Draw();if(!busy&&Chosen!=null)Say(Chosen.hash==current?"当前模型正在使用。":"预览不会修改游戏，点击「应用选中模型」切换。");};
  win.Loaded+=(s,e)=>Draw();
  Say(Chosen==null?"选择自己的 BP Character Studio 模型开始。更换外观前请退出游戏。":"预览后点击应用，进入房间后按 F8 切换。");
  return win;
 }
 [STAThread] public static void Main(){
  try{bool first;using(var gate=new System.Threading.Mutex(true,@"Local\ChillBP.Launcher",out first)){if(!first){MessageBox.Show("启动器已经打开。");return;}var app=new Application();var l=new Launcher();app.Run(l.Create());}}
  catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"ChillBP 启动失败");}
 }
}


