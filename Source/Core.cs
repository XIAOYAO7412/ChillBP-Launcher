using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
class Profile {
 public string label,hash,folder;
 public override string ToString(){return label;}
 public byte[] Read(){
  var b=File.ReadAllBytes(Path.Combine(folder,"model.cbp"));
  if(Setup.Fingerprint(b)!=hash)throw new IOException("模型已被修改，请从原始 .blend 重新导入。");
  return b;
 }
 public static Profile Load(string dir){
  var lines=File.ReadAllLines(Path.Combine(dir,"profile.txt"),Encoding.UTF8);
  return new Profile{label=lines[0],hash=lines[1],folder=dir};
 }
}
class Importer {
 public static string home=AppDomain.CurrentDomain.BaseDirectory;
 public static string Library{get{return Path.Combine(home,"Models");}}
 public static string Log{get{return Path.Combine(home,"LastImport.log");}}
 public static string Find(bool blender){
  string file=blender?"Blender\\blender.exe":"Chill with You Lo-Fi Story\\Chill With You.exe";
  var roots=new List<string>();
  try{
   string steam=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;
   if(!String.IsNullOrEmpty(steam)){
    roots.Add(steam);
    var vdf=Path.Combine(steam,@"steamapps\libraryfolders.vdf");
    if(File.Exists(vdf))foreach(string line in File.ReadLines(vdf)){
     var fields=line.Split('"');
     if(fields.Length>=4&&fields[1]=="path")roots.Add(fields[3].Replace(@"\\",@"\"));
    }
   }
  }catch{}
  foreach(var d in DriveInfo.GetDrives())if(d.DriveType==DriveType.Fixed)foreach(string sub in new[]{"Steam","SteamLibrary",@"Program Files (x86)\Steam"})roots.Add(Path.Combine(d.Name,sub));
  foreach(var root in roots){
   var exe=Path.Combine(root,@"steamapps\common",file);
   if(File.Exists(exe))return blender?exe:Path.GetDirectoryName(exe);
  }
  string local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Blender Foundation\Blender 4.4\blender.exe");
  return blender&&File.Exists(local)?local:"";
 }
 public static string Setting(bool blender){
  try{var p=File.ReadAllLines(Path.Combine(home,"paths.local.txt"))[blender?0:1];
   if(File.Exists(blender?p:Path.Combine(p,"Chill With You.exe")))return p;
  }catch{}
  return Find(blender);
 }
 public static string Quote(string s){if(s.Contains("\""))throw new IOException("路径无效");return "\""+s+"\"";}
 public static Profile ConvertFile(string blender,string file,string game){
  var scene=Path.Combine(game,@"Chill With You_Data\level3");
  if(String.IsNullOrEmpty(game)||!File.Exists(scene))throw new IOException("请先指定游戏目录以读取骨架。");
  if(!File.Exists(blender)||!Path.GetFileName(blender).Equals("blender.exe",StringComparison.OrdinalIgnoreCase))throw new IOException("请指定 Blender 4.4 的 blender.exe。");
  if(!File.Exists(file)||!file.EndsWith(".blend",StringComparison.OrdinalIgnoreCase))throw new IOException("请选择一个可用的 .blend 文件。");
  Directory.CreateDirectory(Library);
  var temp=Path.Combine(Library,".import-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(temp);
  var files=new[]{"import.py","convert.py","skeleton.py","validate.py"};
  try{
   foreach(string name in files)File.WriteAllBytes(Path.Combine(temp,name),Setup.Payload(name));
   string dest=Path.Combine(temp,"model.cbp");
   var si=new ProcessStartInfo(blender,"--background --factory-startup --disable-autoexec "+Quote(file)+" --python-exit-code 1 --python "+Quote(Path.Combine(temp,"import.py"))+" -- "+Quote(dest)+" "+Quote(scene));
   si.WorkingDirectory=temp;si.UseShellExecute=false;si.CreateNoWindow=true;
   si.RedirectStandardError=true;si.RedirectStandardOutput=true;si.StandardOutputEncoding=si.StandardErrorEncoding=Encoding.UTF8;
   si.EnvironmentVariables["PYTHONIOENCODING"]="utf-8";
   using(var proc=Process.Start(si)){
    var stdout=proc.StandardOutput.ReadToEndAsync();var stderr=proc.StandardError.ReadToEndAsync();
    if(!proc.WaitForExit(600000)){proc.Kill();proc.WaitForExit();throw new IOException("转换超过 10 分钟，已停止本次后台转换。");}
    string log=stdout.Result+"\n"+stderr.Result;
    File.WriteAllText(Log,log,Encoding.UTF8);
    if(proc.ExitCode!=0||!File.Exists(dest)||!File.Exists(Path.Combine(temp,"model.json"))){
     string reason=log.Contains("skeleton.py")?"游戏骨架读取失败，请核对游戏版本。":log.Contains("Choose Blender")?"请选择 Blender 4.4.x。":log.Contains("Expected BP")?"请使用 BP Character Studio 导出的角色模型。":"请检查模型骨骼、材质和描边数据。";
     throw new IOException("未能完成转换。"+reason+" 详情见 LastImport.log。");
    }
    var b=File.ReadAllBytes(dest);var hash=Setup.Fingerprint(b);
    if(log.IndexOf("CHILLBP_IMPORT_OK "+hash,StringComparison.OrdinalIgnoreCase)<0)throw new IOException("模型校验未通过。");
    foreach(string name in files)File.Delete(Path.Combine(temp,name));
    string title=Path.GetFileNameWithoutExtension(file);
    File.WriteAllLines(Path.Combine(temp,"profile.txt"),new[]{title,hash},Encoding.UTF8);
    var final=Path.Combine(Library,DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
    Directory.Move(temp,final);
    return Profile.Load(final);
   }
  }finally{
   if(Directory.Exists(temp)){
    foreach(string name in files.Concat(new[]{"profile.txt","model.cbp","model.json"}))File.Delete(Path.Combine(temp,name));
    if(!Directory.EnumerateFileSystemEntries(temp).Any())Directory.Delete(temp);
   }
  }
 }
}
