using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32;

partial class Launcher {
 internal static string Diagnostics(string bl,string game,string log) {
  var lines=new StringBuilder("ChillBP Launcher 0.0.2 / Plugin 1.4.1\r\n");
  lines.AppendLine("系统版本 "+Environment.OSVersion.Version+" / "+(Environment.Is64BitOperatingSystem?"64":"32")+" bit");
  lines.AppendLine("Blender 可用 "+File.Exists(bl));
  if(File.Exists(bl))try{var info=System.Diagnostics.FileVersionInfo.GetVersionInfo(bl);lines.AppendLine("Blender "+info.FileMajorPart+"."+info.FileMinorPart+"."+info.FileBuildPart);}catch{}
  var data=Path.Combine(game,"Chill With You_Data");
  foreach(var item in new[]{@"Managed\Assembly-CSharp.dll","level3",@"Managed\ChillBP.dll",@"ChillBP\current.cbp","ScriptingAssemblies.json","RuntimeInitializeOnLoads.json"}){
   var path=Path.Combine(data,item);
   lines.AppendLine(item+"  "+(!String.IsNullOrEmpty(game)&&File.Exists(path)?"存在":"未检测到"));
  }
  string result="无记录";
  try{
   if(File.Exists(log)){
    result="未识别";
    using(var reader=File.OpenText(log)){
     string line;
     while((line=reader.ReadLine())!=null){
      foreach(string key in new[]{"Choose Blender","Expected BP","No UV map","Missing eye pivots","skeleton.py","KeyError","ValueError","MemoryError","FileNotFoundError","PermissionError","IndexError","AssertionError","RuntimeError","CHILLBP_IMPORT_OK"})
       if(line.Contains(key))result=key;
     }
    }
   }
  }catch{result="无法读取";}
  return lines.AppendLine("上次转换结果（仅分类） "+result).ToString();
 }
 static void WriteText(ZipArchive z,string text){
  using(var w=new StreamWriter(z.CreateEntry("report.txt").Open(),new UTF8Encoding(true)))w.Write(text);
 }
 internal static void ExportReport(string path,string message,Profile profile,string blend){
  if(!String.IsNullOrEmpty(blend)&&!String.Equals(Path.GetExtension(blend),".blend",StringComparison.OrdinalIgnoreCase))throw new IOException("仅支持 .blend 文件。");
  string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
   using(var z=new ZipArchive(f,ZipArchiveMode.Create)){
    WriteText(z,message+"\r\n\r\n包含转换模型 "+(profile!=null)+"\r\n包含原始模型 "+(!String.IsNullOrEmpty(blend)));
    if(profile!=null){
     var bytes=profile.Read();
     using(var dest=z.CreateEntry("model.cbp",CompressionLevel.Fastest).Open())dest.Write(bytes,0,bytes.Length);
    }
    if(!String.IsNullOrEmpty(blend)){
     using(var src=File.OpenRead(blend))
     using(var dest=z.CreateEntry("source.blend",CompressionLevel.Fastest).Open())src.CopyTo(dest,1024*1024);
    }
   }
   if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 void Feedback(){
  var chosen=Chosen;
  var dialog=new Window{Owner=win,Title="ChillBP   /   打包反馈",Width=585,Height=Math.Min(702,SystemParameters.WorkArea.Height-20),WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=win.Background,Foreground=Brushes.White,FontFamily=win.FontFamily,FontSize=14};
  var panel=new StackPanel{Margin=new Thickness(22,15,22,18)};
  dialog.Content=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=panel};
  var space=new Thickness(0,6,0,7);
  Action<string> label=t=>panel.Children.Add(new TextBlock{Text=t,TextWrapping=TextWrapping.Wrap,Margin=space,Foreground=Brushes.LightSteelBlue});
  label("请写下操作步骤、实际结果和预期效果。画面问题请注明时段与灯光。");
  var note=new TextBox{Height=93,MaxLength=5000,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(8)};
  panel.Children.Add(note);
  label("默认仅打包问题描述与下方检测结果。不会附带存档、路径、截图或完整日志。");
  var preview=new TextBox{Text=Diagnostics(blender,game,Importer.Log),IsReadOnly=true,Height=142,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(6),FontSize=13,Background=Brushes.AliceBlue};
  panel.Children.Add(preview);
  var model=new CheckBox{IsChecked=false,IsEnabled=chosen!=null,Content=chosen==null?"附加转换模型（请先在主界面选中模型）":"附加选中的转换模型  ·  model.cbp",Foreground=Brushes.White,Margin=space};
  panel.Children.Add(model);
  if(chosen!=null)panel.Children.Add(new TextBlock{Text=chosen.label,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=Brushes.LightSteelBlue});
  var add=new Button{Content="另选原始 .blend 文件（可选）",Padding=new Thickness(10,6,10,6),Margin=space};
  panel.Children.Add(add);
  string raw=null;
  add.Click+=(s,e)=>{
   if(raw!=null){raw=null;add.Content="另选原始 .blend 文件（可选）";return;}
   var chooser=new OpenFileDialog{Filter="Blender 角色|*.blend",CheckFileExists=true};
   if(chooser.ShowDialog(dialog)==true){
    try{var file=new FileInfo(chooser.FileName);var size=file.Length;raw=file.FullName;
     add.Content=new TextBlock{Text="移除附件  ·  "+(size/1048576.0).ToString("N1")+" MB  ·  "+file.Name,TextTrimming=TextTrimming.CharacterEllipsis};}
    catch{MessageBox.Show(dialog,"无法读取所选文件。");}
   }
  };
  label("角色附件可能包含贴图、动作、脚本或个人路径。请只分享有权提供的文件。公开反馈建议仅提交 report.txt，模型请私下传送。");
  var save=new Button{Content="保存反馈 ZIP 到本机",Background=Brushes.PaleTurquoise,Padding=new Thickness(8,9,8,9),Margin=space};
  panel.Children.Add(save);
  var hint=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=Brushes.PaleTurquoise,Text="不会自动上传。保存后可自行检查内容并发送。"};
  panel.Children.Add(hint);
  bool writing=false;
  dialog.Closing+=(s,e)=>{if(writing)e.Cancel=true;};
  save.Click+=async(s,e)=>{
   var selected=model.IsChecked==true?chosen:null;
   if(selected!=null||raw!=null){
    string contents=(selected!=null?"\n转换后的角色模型（含贴图）":"")+(raw!=null?"\n完整的原始 .blend 文件":"");
    if(MessageBox.Show(dialog,"本次将附加以下私人文件"+contents+"\n\n确定写入本地反馈包吗？","确认模型附件",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   }
   var picker=new SaveFileDialog{Title="保存本地反馈包",Filter="ZIP 文件|*.zip",FileName="ChillBP-"+(selected!=null||raw!=null?"PRIVATE-":"Feedback-")+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip",AddExtension=true,OverwritePrompt=true};
   if(picker.ShowDialog(dialog)!=true)return;
   string path=picker.FileName;
   if(!String.Equals(Path.GetExtension(path),".zip",StringComparison.OrdinalIgnoreCase)){hint.Text="请保存为 .zip 文件。";return;}
   string report=preview.Text+"\r\n问题描述\r\n"+note.Text;
   writing=true;panel.IsEnabled=false;hint.Text="正在打包，请稍候。大模型可能需要数分钟。";
   try{
    await Task.Run(()=>ExportReport(path,report,selected,raw));
    hint.Text="已保存到 "+path+"。未上传。";
    model.IsChecked=false;raw=null;add.Content="另选原始 .blend 文件（可选）";
   }catch(Exception ex){hint.Text="保存失败。"+ex.Message;}
   finally{panel.IsEnabled=true;writing=false;}
  };
  dialog.ShowDialog();
 }
}
