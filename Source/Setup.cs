using System;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Web.Script.Serialization;
class Setup {
 static string data,store,dll,avatar;
 static readonly string[] names={"ScriptingAssemblies.json","RuntimeInitializeOnLoads.json"};
 static readonly UTF8Encoding UTF=new UTF8Encoding(false,true);
 static readonly JavaScriptSerializer json=new JavaScriptSerializer();
 static string At(string name){return Path.Combine(data,name);}
 static string Saved(string name){return Path.Combine(store,name+".original");}
 static void Check(bool ok,string message){if(!ok)throw new IOException(message);}
 static byte[] Registered(string name,byte[] raw){
  var doc=json.Deserialize<Dictionary<string,object>>(UTF.GetString(raw).TrimStart('\uFEFF'));
  var key=name==names[0]?"names":"root";
  object[] array=((System.Collections.IEnumerable)doc[key]).Cast<object>().ToArray();
  Check(!UTF.GetString(raw).Contains("ChillBP"),"清单已有 ChillBP 记录，先还原旧版。");
  if(key=="names"){
   var types=((System.Collections.IEnumerable)doc["types"]).Cast<object>().ToArray();
   Check(array.Length==types.Length && array.Contains("Assembly-CSharp.dll"),"游戏程序集清单格式有变化，已停止。");
   doc["names"]=array.Concat(new object[]{"ChillBP.dll"}).ToArray();
   doc["types"]=types.Concat(new object[]{16}).ToArray();
  }else{
   Check(array.Length>0,"游戏初始化清单格式有变化。");
   doc[key]=array.Concat(new object[]{new {assemblyName="ChillBP",nameSpace="ChillBP",className="Entry",methodName="Init",loadTypes=1,isUnityClass=false}}).ToArray();
  }
  return UTF.GetBytes(json.Serialize(doc));
 }
 static void Write(string path,byte[] bytes){
  string staging=path+".chillbp-"+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllBytes(staging,bytes);
   if(File.Exists(path))File.Replace(staging,path,null);else File.Move(staging,path);
  }finally{if(File.Exists(staging))File.Delete(staging);}
 }
 public static byte[] Payload(string path){
  using(var s=typeof(Setup).Assembly.GetManifestResourceStream(path))
  using(var buf=new MemoryStream()){s.CopyTo(buf);return buf.ToArray();}
 }
 public static string Fingerprint(byte[] data){
  using(var h=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(h.ComputeHash(data)).Replace("-","");
 }
 static bool Compatible(byte[] data,string kind){
  if(kind=="model"){
   var stamp=Path.Combine(store,"chillbp-v1.txt");
   if(!File.Exists(stamp))return false;
   var info=File.ReadAllText(stamp);
   return info.StartsWith("ChillBP 1.4.1 / Launcher ",StringComparison.Ordinal)&&info.EndsWith(" / "+Fingerprint(data),StringComparison.Ordinal);
  }
  if(data.SequenceEqual(Payload("plugin")))return true;
  var mark=Path.Combine(store,"chillbp-v1.txt");
  var hash=Fingerprint(data);
  return hash=="AF3335D980EBCD60507621A5295CC9A7B095A4142A54D35712E4DEB237C3F4DE"||
   (File.Exists(mark)&&File.ReadAllText(mark).StartsWith("ChillBP 1.4.1 / Launcher 0.0.2 / "+hash+" / ",StringComparison.Ordinal));
 }
 static void UpdateExisting(bool verify){
  string marker=Path.Combine(store,"chillbp-v1.txt");
  Check(File.Exists(marker)&&File.Exists(dll)&&File.Exists(avatar),"未找到完整的旧版安装，已保留现有文件。");
  var oldPlugin=File.ReadAllBytes(dll);var oldModel=File.ReadAllBytes(avatar);var oldMarker=File.ReadAllBytes(marker);
  Check(Compatible(oldPlugin,"plugin")&&Compatible(oldModel,"model"),"检测到其他版本或自定义文件，已停止以保护改动。");
  foreach(var name in names){
   Check(File.Exists(Saved(name))&&File.ReadAllBytes(At(name)).SequenceEqual(Registered(name,File.ReadAllBytes(Saved(name)))),"游戏清单已发生变化，未覆盖。请先还原旧版并检查游戏更新。");
  }
  var newPlugin=Payload("plugin");var newModel=selected;
  if(newPlugin.SequenceEqual(oldPlugin)&&newModel.SequenceEqual(oldModel)){Console.WriteLine("已安装 1.4.1，无需重复安装。");return;}
  if(verify){Console.WriteLine("匹配，可以直接升级到 1.4.1。未写入。");return;}
  try{
   Write(avatar,newModel);Write(dll,newPlugin);
   Check(File.ReadAllBytes(avatar).SequenceEqual(newModel)&&File.ReadAllBytes(dll).SequenceEqual(newPlugin),"文件校验失败。");
   Write(marker,UTF.GetBytes(Stamp(newModel)));
  }catch{
   Write(avatar,oldModel);Write(dll,oldPlugin);Write(marker,oldMarker);throw;
  }
  Console.WriteLine("已升级到 1.4.1，原版清单备份已保留。请从 Steam 启动。");
 }

 static void RemoveOwn(string path,string resource){
  if(!File.Exists(path))return;
  Check(Compatible(File.ReadAllBytes(path),resource),"发现不同版本的文件，保留以免误删 "+path);
  File.Delete(path);
 }
 static void Restore(){
  if(!Directory.Exists(store)){Console.WriteLine("未发现此版本的备份，无需还原。");return;}
  Check(File.Exists(Path.Combine(store,"chillbp-v1.txt")),"目录不是此版本创建的，未改动。");
  Check((!File.Exists(dll)||Compatible(File.ReadAllBytes(dll),"plugin"))&&(!File.Exists(avatar)||Compatible(File.ReadAllBytes(avatar),"model")),"文件版本不匹配，请保留现有文件并检查。");
  var restore=new Dictionary<string,byte[]>();
  foreach(string name in names){
   Check(File.Exists(Saved(name)),"缺少原版备份，请保留当前安装并检查 "+Saved(name));
   var orig=File.ReadAllBytes(Saved(name));var current=File.ReadAllBytes(At(name));
   if(current.SequenceEqual(Registered(name,orig)))restore[At(name)]=orig;
   else if(!current.SequenceEqual(orig)){
    Check(!UTF.GetString(current).Contains("ChillBP"),"清单已由其他程序修改，已停止还原以保护改动。请先备份并检查 "+At(name));
    Console.WriteLine("保留游戏更新后的清单 "+name);
   }
  }
  foreach(var item in restore)Write(item.Key,item.Value);
  RemoveOwn(dll,"plugin");RemoveOwn(avatar,"model");
  foreach(string name in names)File.Delete(Saved(name));
  File.Delete(Path.Combine(store,"chillbp-v1.txt"));
  if(!Directory.EnumerateFileSystemEntries(store).Any())Directory.Delete(store);
  Console.WriteLine("已卸载。下次从 Steam 启动即为原版。");
 }
 static void Install(bool verify){
  if(Directory.Exists(store)){UpdateExisting(verify);return;}
  Check(!Directory.Exists(store)&&!File.Exists(dll),"已安装或存在同名文件。请先检查现有安装。");
  var orig=names.Select(n=>File.ReadAllBytes(At(n))).ToArray();
  var patched=names.Select((n,i)=>Registered(n,orig[i])).ToArray();
  var plugin=Payload("plugin");var model=selected;
  Check(model.Length>100000 && Encoding.ASCII.GetString(model,0,4)=="CBP2" && plugin.Length>4096,"安装包不完整。");
  if(verify){Console.WriteLine("检查通过。未写入。");return;}
  Directory.CreateDirectory(store);
  File.WriteAllText(Path.Combine(store,"chillbp-v1.txt"),Stamp(model),UTF);
  try{
   for(int i=0;i<2;i++)Write(Saved(names[i]),orig[i]);
   Write(avatar,model);Write(dll,plugin);
   for(int i=0;i<2;i++){
    Check(File.ReadAllBytes(At(names[i])).SequenceEqual(orig[i]),"安装过程中清单被修改。");
    Write(At(names[i]),patched[i]);
   }
   Check(File.ReadAllBytes(dll).SequenceEqual(plugin)&&File.ReadAllBytes(avatar).SequenceEqual(model),"文件校验失败。");
  }catch{
   // If the backup write itself was interrupted the game is still pristine.
   if(names.All(n=>File.Exists(Saved(n))))Restore();
   else{
    foreach(var name in names)if(File.Exists(Saved(name)))File.Delete(Saved(name));
    File.Delete(Path.Combine(store,"chillbp-v1.txt"));
    if(!Directory.EnumerateFileSystemEntries(store).Any())Directory.Delete(store);
   }
   throw;
  }
  Console.WriteLine("安装完成。请从 Steam 启动游戏，进入房间后按 F8 切换外观。");
 }
 public static bool GameOpen(string game){
  string exe=Path.GetFullPath(Path.Combine(game,"Chill With You.exe"));
  foreach(var p in Process.GetProcessesByName("Chill With You")){
   using(p){
    try{
     if(p.HasExited)continue;
     if(String.Equals(Path.GetFullPath(p.MainModule.FileName),exe,StringComparison.OrdinalIgnoreCase))return true;
    }catch{return true;}
   }
  }
  return false;
 }
 static byte[] selected;
 static string Stamp(byte[] bytes){return "ChillBP 1.4.1 / Launcher 0.0.2 / "+Fingerprint(Payload("plugin"))+" / "+Fingerprint(bytes);}
 public static void Run(string game,byte[] model,bool restore,bool verify){
   game=Path.GetFullPath(game);
   data=Path.Combine(game,"Chill With You_Data");store=At("ChillBP");dll=At(@"Managed\ChillBP.dll");avatar=Path.Combine(store,"current.cbp");
   Check(File.Exists(Path.Combine(game,"Chill With You.exe"))&&File.Exists(At(@"Managed\Assembly-CSharp.dll"))&&File.Exists(At("level3")),"请选择正确的游戏目录。");
   Check(verify||!GameOpen(game),"请先完全退出游戏，导入的模型已保留。");
   if(restore){Restore();return;}
   Check(model!=null&&model.Length>100000&&Encoding.ASCII.GetString(model,0,4)=="CBP2","模型文件不完整。");
   selected=model;
   try{Install(verify);}finally{selected=null;}
 }
}

