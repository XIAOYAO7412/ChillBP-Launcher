using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
namespace ChillBP {
public sealed class Entry : MonoBehaviour {
 public static void Init(){
  var go=new GameObject("ChillBP"); DontDestroyOnLoad(go);go.hideFlags=HideFlags.HideAndDontSave;
  go.AddComponent<Entry>();
  Debug.Log("[ChillBP 1.4.1] ready");

 }
 static readonly HashSet<string> clothing=new HashSet<string>{"Face","Body","Badge1","Paka1","Top1","Bottom1","Socks","Hair1","Hair_type2","HairPin_Done","HairPin_Dot","HairPin_Shoot"};
 public SkinnedMeshRenderer skin,face,body;
 public readonly Dictionary<string,int> shapes=new Dictionary<string,int>(),original=new Dictionary<string,int>();
 readonly List<Object> owned=new List<Object>();
 readonly Dictionary<Renderer,bool> hidden=new Dictionary<Renderer,bool>();
 bool active=true; float retry; bool started;
 static string folder {get{return Path.Combine(Application.dataPath,"ChillBP");}}
 void Update(){

  if(Input.GetKeyDown(KeyCode.F8))Toggle();
  if(started && (!driver || !body || !skin || !face)){Clear();retry=Time.unscaledTime+.3f;}
  if(started||Time.unscaledTime<retry)return;
  retry=Time.unscaledTime+1.5f;
  foreach(var a in Object.FindObjectsOfType<Animator>()){
   if(a.name!="Character" || !a.isHuman)continue;
   try{if(Attach(a)){Switch();return;}}
   catch(Exception e){Clear(); Debug.LogError("[ChillBP] "+e);retry=Time.unscaledTime+20;return;}
  }

 }
 public bool Attach(Animator actor){
  var renderers=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
  body=renderers.FirstOrDefault(s=>s.name=="Body");face=renderers.FirstOrDefault(s=>s.name=="Face");
  if(!body||!face||!face.sharedMesh||!body.sharedMesh)return false;
  Transform root=body.transform.parent;
  var map=new Dictionary<string,Transform>();
  foreach(var t in root.GetComponentsInChildren<Transform>(true))if(t.name.StartsWith("Character_"))map[t.name]=t;
  if(!map.ContainsKey("Character_Hips"))return false;
  for(int i=0;i<face.sharedMesh.blendShapeCount;i++){
   string n=face.sharedMesh.GetBlendShapeName(i);original[n.Substring(n.LastIndexOf('.')+1)]=i;
  }
  var go=new GameObject("BP_Avatar");go.SetActive(false);go.layer=body.gameObject.layer;go.transform.SetParent(root,false);
  skin=go.AddComponent<SkinnedMeshRenderer>();skin.updateWhenOffscreen=true;skin.quality=SkinQuality.Bone4;
  skin.renderingLayerMask=body.renderingLayerMask;
  using(var r=new BinaryReader(File.OpenRead(Path.Combine(folder,"current.cbp"))))Load(r,map);
  skin.localBounds=new Bounds(Vector3.zero,Vector3.one*5);
  driver=actor;previousCull=actor.cullingMode;skull=map["Character_Head"];KeepMotion();ResetGaze();started=true;go.SetActive(true);
  Debug.Log("[ChillBP] attached, bones="+skin.bones.Length+" shapes="+shapes.Count+" materials="+skin.sharedMaterials.Length);
  return true;
 }
 // Animator visibility is determined by the original imported renderers. The new
 // skinned mesh is not one of those. Do not touch controller speed or game pauses.
 Animator driver;
 AnimatorCullingMode previousCull;
 Transform skull;
 float globalCheck,diagnosticTime;
 readonly List<Renderer> scan=new List<Renderer>(64);
 readonly List<Renderer> gone=new List<Renderer>();
 readonly HashSet<Renderer> props=new HashSet<Renderer>();
 void KeepMotion(){
  if(driver && driver.cullingMode!=AnimatorCullingMode.AlwaysAnimate)
   driver.cullingMode=AnimatorCullingMode.AlwaysAnimate;
 }
 static bool Clothing(string n){
  return clothing.Contains(n)||n=="Body1"||n=="Bottom2"||n=="Top2"||n=="Top3"||
   n=="Autumn"||n=="Badge_Autumn"||n=="m_Headphone"||n.StartsWith("Costume_",StringComparison.Ordinal);
 }
 bool Worn(Renderer r,bool local){
  if(!r||r==skin||!(r is MeshRenderer||r is SkinnedMeshRenderer))return false;
  if(local&&(r==body||r==face||r.transform.IsChildOf(skull)||Clothing(r.name)))return true;
  var s=r as SkinnedMeshRenderer;
  if(!s)return false;
  var t=s.transform;
  bool costume=false;
  while(t&&t!=driver.transform){
   if(t.name.StartsWith("Costume_",StringComparison.Ordinal)){costume=true;break;}
   t=t.parent;
  }
  if(local&&costume)return true;
  if(!local && (!costume&&!Clothing(s.name)))return false;
  if(s.name.StartsWith("m_",StringComparison.Ordinal))return false;
  if(local&&s.sharedMesh&&Clothing(s.sharedMesh.name))return true;
  // Supplemental outfits can remain outside the original character tree.
  if(!local&&costume&&s.gameObject.scene==driver.gameObject.scene)return true;
  if(s.rootBone&&s.rootBone.IsChildOf(driver.transform)&&s.rootBone.name.StartsWith("Character_"))return true;
  int count=0;
  foreach(var b in s.bones)if(b&&b.IsChildOf(driver.transform)&&b.name.StartsWith("Character_")&&++count>=2)return true;
  return false;
 }
 void Discover(Renderer r,bool local){
  if(!r||r==skin||hidden.ContainsKey(r)||(local&&props.Contains(r)))return;
  if(!Worn(r,local)){if(local)props.Add(r);return;}
  hidden.Add(r,r.forceRenderingOff);r.forceRenderingOff=true;
  if(Clothing(r.name)&&!clothing.Contains(r.name))Debug.Log("[ChillBP 1.4.1] masked "+r.name+" / "+r.transform.parent);
 }
 void HideClothes(bool force){
  driver.GetComponentsInChildren<Renderer>(true,scan);
  foreach(var r in scan)Discover(r,true);
  if(force||Time.unscaledTime>=globalCheck){
   globalCheck=Time.unscaledTime+.5f;
   foreach(var r in Object.FindObjectsOfType<SkinnedMeshRenderer>())if(!r.transform.IsChildOf(driver.transform))Discover(r,false);
   gone.Clear();foreach(var p in hidden)if(!p.Key)gone.Add(p.Key);
   foreach(var r in gone)hidden.Remove(r);
   if(props.Count>100)props.Clear();
  }
  foreach(var p in hidden)if(p.Key&&!p.Key.forceRenderingOff)p.Key.forceRenderingOff=true;
 }
 void ShowOriginal(){
  foreach(var p in hidden)if(p.Key)p.Key.forceRenderingOff=p.Value;
  hidden.Clear();props.Clear();scan.Clear();gone.Clear();
 }
 public void Toggle(){active=!active;Switch();}
 bool Visible(){return (body&&body.enabled&&body.gameObject.activeInHierarchy)||(face&&face.enabled&&face.gameObject.activeInHierarchy);}
 void Switch(){
  if(!started||!driver)return;
  KeepMotion();
  if(active)HideClothes(true);else{ShowOriginal();ResetGaze();}
  if(skin)skin.enabled=active&&Visible();
  Debug.Log("[ChillBP 1.4.1] selected="+(active?"BP":"original")+" masked="+hidden.Count+" animator="+driver.cullingMode);
 }
 void Clear(){
  ShowOriginal();
  if(driver)driver.cullingMode=previousCull;
  if(glanceHead)Destroy(glanceHead.gameObject);glanceHead=null;leftGrip=rightGrip=null;driver=null;skull=null;
  if(skin)Destroy(skin.gameObject);foreach(var o in owned)if(o)Destroy(o);
  surfaces=null;jacketAtlas=null;dusk=false;irises.Clear();lightEyes.Clear();darkEyes.Clear();night=false;checkAt=0;
  owned.Clear();shapes.Clear();original.Clear();started=false;skin=face=body=null;
 }
 void OnDestroy(){Clear();}

 float Weight(string key){int index;return original.TryGetValue(key,out index)?Mathf.Clamp(face.GetBlendShapeWeight(index),0,100):0;}
 void Set(string key,float value){int i;if(shapes.TryGetValue(key,out i))skin.SetBlendShapeWeight(i,Mathf.Clamp(value,0,100));}
 public void Animate(){
  float blink=Mathf.Max(Weight("Eye_blink"),Mathf.Max(Weight("Eye_blink_L"),Weight("Eye_blink_R")));
  float smile=Mathf.Max(Weight("Eye_smile"),Mathf.Max(Weight("Eye_happy"),Weight("Eye_smile2")));
  Set("Blink",blink);Set("SmileEyes",Mathf.Min(smile,100-blink));
  float free=Mathf.Max(0,100-blink-smile)*.01f;
  Set("AngryEyes",Weight("Eye_anger")*free);Set("SadEyes",Weight("Eye_sad")*free);
  float open=Weight("Mouth_a")+.52f*Weight("Mouth_e")+.25f*Weight("Mouth_i");
  float round=Weight("Mouth_o")+.6f*Weight("Mouth_u"); float happy=Weight("Mouth_happy");
  float f=100/Mathf.Max(100,open+round+happy);
  Set("Open",open*f);Set("Round",round*f);Set("Happy",happy*f);
  Set("Smile",Weight("Mouth_smile")+Weight("Mouth_smile2")+.6f*Weight("Mouth_niyari"));
  Set("Sad",Weight("Mouth_sad")+Weight("Mouth_anger"));
  Set("BrowsUp",Weight("Eyeblow_up_L")+Weight("Eyeblow_fun_L"));
  Set("BrowsDown",Weight("Eyeblow_anger_L")+.5f*Weight("Eyeblow_down_L"));
  Set("BrowsSad",Weight("Eyeblow_sad_L"));
 }
 // Local additive gaze. No writes to the game's eye transforms or animator.
 readonly System.Random gazeRandom=new System.Random();
 Camera roomCamera;
 float cameraRetry,untilGlance,hold,untilShift,elapsed;
 Vector2 aim,velocity,drift;
 float Range(float lo,float hi){return lo+(hi-lo)*(float)gazeRandom.NextDouble();}
 void ResetGaze(){
  ReleaseTurn();roomCamera=null;cameraRetry=hold=elapsed=untilShift=0;untilGlance=Range(52f,68f);
  aim=velocity=drift=Vector2.zero;
 }
 bool ViewsActor(Camera cam){
  if(!cam||!cam.isActiveAndEnabled||cam.cameraType!=CameraType.Game||(cam.cullingMask&(1<<skin.gameObject.layer))==0)return false;
  Vector3 uv=cam.WorldToViewportPoint(skull.position);
  return uv.z>cam.nearClipPlane && uv.z<cam.farClipPlane && uv.x>-.2f && uv.x<1.2f && uv.y>-.2f && uv.y<1.2f;
 }
 Camera FindView(){
  if(Time.unscaledTime>=cameraRetry){
   cameraRetry=Time.unscaledTime+.45f;
   var main=Camera.main;
   if(ViewsActor(main))roomCamera=main;
   else{
    roomCamera=null;float best=-10000;
    foreach(var c in Camera.allCameras){
     if(!ViewsActor(c))continue;
     float score=(c.name=="MainCamera"?50:0)+(c.targetTexture==null?4:0)+(c.orthographic?0:1);
     if(score>best){roomCamera=c;best=score;}
    }
   }
  }
  return roomCamera;
 }
 // Only the BP skin uses this child. The game can keep animating its own
 // head, gaze and props without accumulating our rotation between frames.
 Transform glanceHead,leftGrip,rightGrip;
 Vector2 turn,turnSpeed;
 bool HandNearFace(){
  var p=skull.TransformPoint(new Vector3(0,.012f,.076f));
  return (leftGrip&&(leftGrip.position-p).sqrMagnitude<.0441f)||
         (rightGrip&&(rightGrip.position-p).sqrMagnitude<.0441f);
 }
 void BindGlance(Transform[] bones,Dictionary<string,Transform> map){
  Transform head=map["Character_Head"];
  int k=Array.IndexOf(bones,head);
  if(k<0)throw new Exception("BP head binding missing");
  glanceHead=new GameObject("BP_GlanceHead").transform;
  glanceHead.SetParent(head,false);
  bones[k]=glanceHead;
  map.TryGetValue("Character_LeftHandMiddle1",out leftGrip);
  map.TryGetValue("Character_RightHandMiddle1",out rightGrip);
 }
 void ReleaseTurn(){
  turn=turnSpeed=Vector2.zero;
  if(glanceHead)glanceHead.localRotation=Quaternion.identity;
 }


 void StepGaze(float dt){
  if(!skull||!skin||!face||dt<=0)return;
  elapsed+=dt;
  Vector3 local=Vector3.forward;var cam=FindView();
  if(cam){
   var center=skull.TransformPoint(new Vector3(0,.047f,.06f));
   var ray=cam.orthographic?-cam.transform.forward:(cam.transform.position-center).normalized;
   local=skull.InverseTransformDirection(ray);
  }
  float facing=cam?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.025f,.32f,local.z)):0;
  // Wait a full interval even on first load. Count the interval from onset
  // to onset and defer contact while a hand or mug is at the mouth.
  bool busy=HandNearFace();
  untilGlance-=dt;
  if(hold>0)hold=busy||facing<=0?0:Mathf.Max(0,hold-dt);
  else if(untilGlance<=0&&facing>.48f&&!busy){
   hold=Range(.94f,1.10f);
   untilGlance=Range(52f,68f);
  }
  if((untilShift-=dt)<=0){
   drift=new Vector2(Range(-.11f,.11f),Range(-.08f,.08f));untilShift=Range(1.4f,3.3f);
  }
  var requested=new Vector2(Weight("Eye_look_right")-Weight("Eye_look_left"),Weight("Eye_look_up")-Weight("Eye_look_down"))*.01f;
  float yaw=Mathf.Atan2(local.x,Mathf.Max(local.z,.05f));
  float pitch=Mathf.Asin(Mathf.Clamp(local.y,-1,1));
  float amount=hold>0?facing:0;
  var desired=new Vector2(Mathf.Clamp(yaw*Mathf.Rad2Deg*.185f,-5f,5f),
     Mathf.Clamp(pitch*Mathf.Rad2Deg*.16f+.5f,-1.5f,2f))*amount;
  turn=Vector2.SmoothDamp(turn,desired,ref turnSpeed,hold>0?.186f:.221f,120,dt);
  var added=Quaternion.Euler(-turn.y,turn.x,-.035f*turn.x);
  if(glanceHead)glanceHead.localRotation=added;
  // The eyes lead slightly. Only compensate for the remaining viewing angle.
  var residual=Quaternion.Inverse(added)*local;
  float dx=Mathf.Atan2(residual.x,Mathf.Max(.05f,residual.z));
  float dy=Mathf.Asin(Mathf.Clamp(residual.y,-1,1));
  var contact=new Vector2(Mathf.Clamp(dx*1.66f,-.78f,.78f),Mathf.Clamp(dy*2.9f+.112f,-.57f,.75f));
  Vector2 idle=requested*.68f+drift+new Vector2(.018f*Mathf.Sin(2.34f*elapsed),-.18f+.017f*Mathf.Sin(1.58f*elapsed));
  var target=Vector2.Lerp(idle,contact+drift*.07f,amount);


  target=Vector2.ClampMagnitude(target,1f);
  aim=Vector2.SmoothDamp(aim,target,ref velocity,hold>0?.083f:.122f,12,dt);
  float shut=Mathf.Max(Weight("Eye_blink"),Mathf.Max(Weight("Eye_blink_R"),Weight("Eye_blink_L")));
  shut=Mathf.Max(shut,Mathf.Max(Weight("Eye_smile"),Mathf.Max(Weight("Eye_smile2"),Weight("Eye_happy"))));
  float visible=100f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(6,76,shut)))*(1-.008f*Weight("Eye_sad"));
  Set("LookPosX",visible*Mathf.Max(0,aim.x));Set("LookNegX",visible*Mathf.Max(0,-aim.x));
  Set("LookUp",visible*Mathf.Max(0,aim.y));Set("LookDown",visible*Mathf.Max(0,-aim.y));
 }


 // Only read the active room settings. Avoid creating a save manager or
 // populating missing dictionary entries when testing or changing scenes.
 static readonly System.Reflection.FieldInfo liveSettings=typeof(Bulbul.SaveDataManager).GetField("_instance",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
 readonly List<Material> irises=new List<Material>(2);
 readonly List<Texture2D> lightEyes=new List<Texture2D>(2),darkEyes=new List<Texture2D>(2);
 float checkAt;
 bool night;
 static bool NightSelected(Dictionary<Bulbul.WindowViewType,Bulbul.WindowViewData> views){
  Bulbul.WindowViewData v;
  return views!=null&&views.TryGetValue(Bulbul.WindowViewType.Night,out v)&&v!=null&&v.IsActive;
 }
 void UpdatePalette(){
  if(Time.unscaledTime<checkAt)return;
  checkAt=Time.unscaledTime+.45f;
  if(liveSettings==null)return;
  var data=liveSettings.GetValue(null) as Bulbul.SaveDataManager;
  if(data!=null&&data.EnviromentData!=null){
   var views=data.EnviromentData.WindowViewDic;
   ChoosePalette(NightSelected(views),SunsetSelected(views));
  }
 }
 void ChoosePalette(bool dark,bool sunset){
  sunset=(!dark&&sunset);
  if(night==dark&&dusk==sunset)return;
  night=dark;dusk=sunset;RoomTones();
  for(int i=0;i<irises.Count;i++){
   var mat=irises[i];if(!mat)continue;
   var tex=night?darkEyes[i]:lightEyes[i];
   if(mat.HasProperty("_MainTex"))mat.SetTexture("_MainTex",tex);
   if(mat.HasProperty("_BaseMap"))mat.SetTexture("_BaseMap",tex);
  }
 }
 static void GradeEye(Texture2D t,Color32[] source,bool green,bool dark){
  float boost=dark?.235f:.045f;
  float gain=green?(dark?.840f:.862f):(dark?1f:.974f);
  var rgb=new Color32[source.Length];
  for(int k=0;k<rgb.Length;k++){
   var c=source[k];int hi=Math.Max(c.r,Math.Max(c.g,c.b));
   int lo=Math.Min(c.r,Math.Min(c.g,c.b));
   // Preserve neutral glints and avoid tinting the whites.
   float scale=Mathf.Lerp(1f,gain,Mathf.Clamp01((hi-lo)/26f));
   rgb[k]=new Color32((byte)Math.Max(0,scale*(c.r-boost*(hi-c.r))),
                      (byte)Math.Max(0,scale*(c.g-boost*(hi-c.g))),
                      (byte)Math.Max(0,scale*(c.b-boost*(hi-c.b))),c.a);
  }
  t.SetPixels32(rgb);t.Apply(true,true);
 }



 // Per-surface lighting for this BP wardrobe. Only update on a room change.
 // Keep the game lights, camera, exposure and other renderers untouched.
 Texture2D jacketAtlas;
 Material[] surfaces;
 bool dusk;
 static bool SunsetSelected(Dictionary<Bulbul.WindowViewType,Bulbul.WindowViewData> views){
  Bulbul.WindowViewData v;
  return views!=null&&views.TryGetValue(Bulbul.WindowViewType.Sunset,out v)&&v!=null&&v.IsActive;
 }
 static void Paint(Material mat,string name, Color c){if(mat.HasProperty(name))mat.SetColor(name,c);}
 static void Tone(Material mat,Color c){
  Paint(mat,"_Color",c);Paint(mat,"_BaseColor",c);
 }
 static void LightResponse(Material m,float floor,float unlit,float mono){
  Prop(m,"_LightMinLimit",floor);Prop(m,"_AsUnlit",unlit);Prop(m,"_MonochromeLighting",mono);
 }
 static void Cel(Material m,Color shade,float amount,float threshold,float blur,float second){
  Paint(m,"_ShadowColor",shade);Prop(m,"_ShadowStrength",amount);
  Prop(m,"_ShadowBorder",threshold);Prop(m,"_ShadowBlur",blur);
  Paint(m,"_Shadow2ndColor",new Color(.42f,.34f,.47f,second));
 }
 static void EdgeLight(Material m,Color tone,float edge){
  Prop(m,"_UseRim",1);Paint(m,"_RimColor",tone);
  Prop(m,"_RimBorder",edge);Prop(m,"_RimBlur",.045f);
  Prop(m,"_RimFresnelPower",1.55f);Prop(m,"_RimEnableLighting",.42f);
  Prop(m,"_RimShadowMask",.22f);Prop(m,"_RimDirStrength",0);
 }
 void RoomTones(){
  if(surfaces==null)return;
  foreach(var mat in surfaces){
   if(!mat)continue;
   string n=mat.name;
   if(n=="BP_Choker"){
    Tone(mat,night?new Color(.868f,.89f,.963f):new Color(1.04f,1.008f,.944f));
    LightResponse(mat,night?.54f:.66f,.28f,.86f);
    Cel(mat,new Color(.64f,.67f,.72f),.87f,.42f,.014f,0);
   }else if(n=="BP_Pendant"){
    EdgeLight(mat,new Color(.62f,.736f,.75f,.43f),.61f);
    Tone(mat,night?new Color(.83f,.962f,1.024f):new Color(1f,.951f,.933f));
    LightResponse(mat,night?.52f:.65f,.19f,.68f);
    Cel(mat,new Color(.63f,.65f,.73f),.91f,.596f,.014f,.06f);
   }else if(n=="BP_Cotton"){
    Tone(mat,night?new Color(.936f,.965f,1.02f):new Color(.946f,.929f,.91f));
    LightResponse(mat,night?.39f:.46f,.128f,.66f);
    Cel(mat,night?new Color(.71f,.74f,.805f):new Color(.75f,.71f,.626f),.85f,.483f,.009f,.04f);
   }else if(n=="BP_Brass"){
    EdgeLight(mat,new Color(.77f,.678f,.36f,.47f),.546f);
    Tone(mat,night?new Color(.993f,1.015f,.985f):new Color(1.01f,.995f,.831f));
    LightResponse(mat,night?.49f:.53f,.23f,.67f);
    Cel(mat,new Color(.69f,.585f,.466f),.94f,.568f,.01f,.05f);
   }else if(n=="BP_HairGlint"){
    Tone(mat,night?new Color(.811f,.836f,.887f):dusk?new Color(.91f,.91f,.96f):new Color(.96f,.965f,.99f));
   }else if(n=="WingOutline"){
    Tone(mat,night?new Color(.22f,.213f,.268f):new Color(.18f,.156f,.18f));
   }else if(n.IndexOf("outline",StringComparison.OrdinalIgnoreCase)>=0){
    if(n=="FabricOutline")Tone(mat,night?new Color(.112f,.098f,.155f):new Color(.115f,.081f,.097f));
    if(n.Contains("_har_"))Tone(mat,night?new Color(.231f,.226f,.345f):new Color(.221f,.210f,.301f));
   }else if(n.Contains("_har_")){
    EdgeLight(mat,night?new Color(.77f,.80f,.93f,.31f):new Color(.815f,.81f,.84f,.215f),.86f);
    Tone(mat,night?new Color(1f,.925f,.953f):dusk?new Color(.987f,.922f,.972f):new Color(.963f,.894f,.875f));
    LightResponse(mat,night?.46f:.43f,night?.205f:.17f,night?.80f:.57f);
    Cel(mat,night?new Color(.690f,.699f,.872f):new Color(.61f,.64f,.841f),.94f,night?.344f:.538f,.009f,.13f);
   }else if(n.Contains("_hdt_")){
    EdgeLight(mat,new Color(.91f,.92f,.94f,.42f),.776f);
    Tone(mat,night?new Color(1f,.919f,.879f):new Color(.982f,.894f,.83f));
    LightResponse(mat,.53f,.24f,.92f);
    Cel(mat,new Color(.689f,.67f,.69f),.91f,.548f,.012f,.11f);
   }else if(n.Contains("skin")){
    bool facePart=n.Contains("_fac_");
    Tone(mat,night?new Color(.925f,.899f,.98f):dusk?new Color(.993f,.967f,.968f):new Color(.997f,.955f,.922f));
    LightResponse(mat,night?.444f:.49f,night?.197f:.22f,night?.78f:.73f);
    Cel(mat,night?new Color(.79f,.806f,.857f):new Color(.80f,.586f,.538f),night?.65f:.72f,facePart?.285f:.512f,.019f,0);
   }else if(n.Contains("_bdu_mdn_")){
    EdgeLight(mat,night?new Color(.35f,.35f,.51f,.29f):new Color(.416f,.356f,.32f,.22f),.774f);
    Tone(mat,night?new Color(.83f,.843f,1.01f):dusk?new Color(.957f,.868f,.853f):new Color(.899f,.793f,.768f));
    LightResponse(mat,night?.385f:.34f,.105f,night?.72f:.68f);
    Cel(mat,night?new Color(.594f,.599f,.724f):new Color(.513f,.396f,.399f),night?.89f:.965f,night?.436f:.543f,.008f,night?.14f:.22f);
   }else if(n.Contains("_hde_ear_")){
    LightResponse(mat,night?.72f:.89f,night?.48f:.71f,.90f);
    Tone(mat,night?new Color(.91f,.96f,1.00f):Color.white);
   }
  }
 }


 void LateUpdate(){
  if(!started||!driver||!skin||!body||!face)return;
  KeepMotion();
  if(active){
   HideClothes(false);
   bool show=Visible();if(skin.enabled!=show)skin.enabled=show;
   if(show){UpdatePalette();Animate();if(driver.speed>0)StepGaze(Mathf.Min(Time.deltaTime,.08f));}
  }
  if(Time.unscaledTime>diagnosticTime){
   diagnosticTime=Time.unscaledTime+30;
   if(driver.isActiveAndEnabled && driver.layerCount>0)Debug.Log("[ChillBP 1.4.1] masked="+hidden.Count+" cull="+driver.cullingMode+" speed="+driver.speed+" state="+driver.GetCurrentAnimatorStateInfo(0).normalizedTime);
  }
 } static int Count(BinaryReader r,int max){int n=r.ReadInt32();if(n<0||n>max)throw new InvalidDataException("count "+n);return n;}
 static byte[] Blob(BinaryReader r,int max){int n=Count(r,max);var b=r.ReadBytes(n);if(n!=b.Length)throw new EndOfStreamException();return b;}
 static string Str(BinaryReader r){return Encoding.UTF8.GetString(Blob(r,512));}
 static Vector3 Vec(BinaryReader r){return new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());}
 Texture2D Tex(byte[] data){
  var t=new Texture2D(2,2,TextureFormat.RGBA32,true);owned.Add(t);
  if(!ImageConversion.LoadImage(t,data,false))throw new InvalidDataException("texture");
  t.wrapMode=TextureWrapMode.Repeat;t.anisoLevel=4;return t;
 }
 static void Prop(Material m,string s,float f){if(m.HasProperty(s))m.SetFloat(s,f);}
 Material Make(string n,byte[] b,byte[] mask){
  bool clothData=n.Contains("_bdu_mdn_")&&mask.Length>=12&&Encoding.ASCII.GetString(mask,0,4)=="BPA1";
  var shader=Shader.Find(mask.Length>0&&!clothData?"Hidden/lilToonCutout":"lilToon");
  if(!shader||!shader.isSupported)shader=Shader.Find("Universal Render Pipeline/Unlit");
  if(!shader)throw new Exception("No character shader");
  var mat=new Material(shader);owned.Add(mat);mat.name=n;
  Texture2D tex=b.Length>0?Tex(b):Texture2D.whiteTexture;
  bool glint=n=="BP_HairGlint";
  if(n=="BP_Cotton"||n=="BP_Brass"||n=="BP_Choker"||n=="BP_Pendant"){
   if(!jacketAtlas)throw new InvalidDataException("Jacket atlas missing");
   tex=jacketAtlas;
  }
  if(glint){
   int w=BitConverter.ToInt32(mask,0),h=BitConverter.ToInt32(mask,4);
   if(w<=0||w>2048||h<=0||h>2048||mask.Length!=8+w*h)throw new InvalidDataException("UV1 mask");
   var t=new Texture2D(w,h,TextureFormat.RGBA32,true);owned.Add(t);var px=new Color32[w*h];
   for(int i=0;i<px.Length;i++)px[i]=new Color32(224,229,242,mask[8+i]);
   t.SetPixels32(px);t.Apply(true,true);tex=t;
   mat.renderQueue=2451;Prop(mat,"_Cutoff",.62f);Prop(mat,"_AlphaClip",1);mat.EnableKeyword("_ALPHATEST_ON");
  }else if(mask.Length>0&&!clothData){
   var t=Tex(mask);var px=t.GetPixels32();var col=tex.GetPixel(0,0);
   for(int i=0;i<px.Length;i++){float a=px[i].r/255f;px[i]=new Color(col.r,col.g,col.b,a);}
   t.SetPixels32(px);t.Apply();tex=t;
   mat.renderQueue=2450;Prop(mat,"_Cutoff",.45f);Prop(mat,"_AlphaClip",1);mat.EnableKeyword("_ALPHATEST_ON");
  }
  if(n.Contains("_eye_")&&tex!=Texture2D.whiteTexture){
   var originalPixels=tex.GetPixels32();
   bool green=n.Contains("_eye_R_");
   var nightTex=new Texture2D(tex.width,tex.height,TextureFormat.RGBA32,true);
   owned.Add(nightTex);nightTex.wrapMode=tex.wrapMode;nightTex.anisoLevel=tex.anisoLevel;
   GradeEye(tex,originalPixels,green,false);GradeEye(nightTex,originalPixels,green,true);
   irises.Add(mat);lightEyes.Add(tex);darkEyes.Add(nightTex);
  }
  if(n.Contains("_bdu_mdn_") && tex!=Texture2D.whiteTexture){
   if(clothData&&(BitConverter.ToInt32(mask,4)!=tex.width||BitConverter.ToInt32(mask,8)!=tex.height||mask.Length!=12+tex.width*tex.height))
    throw new InvalidDataException("Wardrobe detail dimensions");
   var rgb=tex.GetPixels32();
   if(clothData&&mat.HasProperty("_ShadowBorderMask")){
    int width=tex.width/2,height=tex.height/2;
    var data=new Color32[width*height];
    for(int y=0;y<height;y++)for(int x=0;x<width;x++){
     int id=12+2*(x+y*tex.width);
     int k0=mask[id],k1=mask[id+1],k2=mask[id+tex.width],k3=mask[id+tex.width+1];
     int sum=(k0&127)+(k1&127)+(k2&127)+(k3&127);
     int open=((k0&128)+(k1&128)+(k2&128)+(k3&128))/128;
     int v=140+(sum*79)/508+9*open;
     data[y*width+x]=new Color32((byte)v,255,255,255);
    }
    var visibility=new Texture2D(width,height,TextureFormat.RGBA32,true,true);
    owned.Add(visibility);visibility.anisoLevel=4;
    visibility.SetPixels32(data);visibility.Apply(true,true);
    mat.SetTexture("_ShadowBorderMask",visibility);
    mat.SetVector("_ShadowAOShift",new Vector4(1,0,1,0));
   }
   // Visibility only has 256 possible values. Compute the fold response
   // once for each material class instead of doing it per pixel per frame.
   var table=new Vector3[768];
   for(int v=0;v<256;v++){
    float light=(v&127)*(1f/127f);
    float cavity=1-light;
    float fold=Mathf.SmoothStep(0,1,Mathf.Clamp01((.835f-light)*3.4f));
    bool closed=(v&128)==0;
    for(int slot=0;slot<3;slot++){
     float depth=slot==0?.059f*cavity+.099f*fold+(closed?.052f:0):
      slot==1?.087f*cavity+.166f*fold+(closed?.209f:0):.047f*cavity+.061f*fold;
     table[slot*256+v]=new Vector3(1-depth,1-depth*1.19f,1-depth*1.101f)*(slot==1?.815f:1f);
    }
   }
   for(int k=0;k<rgb.Length;k++){
    var c=rgb[k];
    int v=clothData?mask[k+12]:255;
    int slot=c.r>200&&c.g>190&&c.b>159?0:c.r<152&&c.g<146&&c.b<146?1:2;
    var f=table[slot*256+v];
    rgb[k]=new Color32((byte)(c.r*f.x),(byte)(c.g*f.y),(byte)(c.b*f.z),c.a);
   }
   tex.SetPixels32(rgb);tex.Apply(true,true);jacketAtlas=tex;
  }
  if(mat.HasProperty("_MainTex"))mat.SetTexture("_MainTex",tex);
  if(mat.HasProperty("_BaseMap"))mat.SetTexture("_BaseMap",tex);
  bool line=n.ToLowerInvariant().Contains("outline");
  bool hair=n.Contains("_har_"),wing=n.Contains("_hdt_"),faceMat=n.Contains("_fac_"),skinMat=n.Contains("skin"),iris=n.Contains("_eye_");
  bool jewel=n.Contains("_hde_ear_");
  bool coat=n.Contains("_bdu_mdn_"),lash=n.Contains("eyelash")||n.Contains("_brw_");
  Color tint=Color.white;
  if(line)tint=n=="FabricOutline"?new Color(.104f,.071f,.098f):n=="JewelOutline"?new Color(.195f,.16f,.28f):n=="WingOutline"?new Color(.13f,.117f,.143f):hair?new Color(.227f,.223f,.315f):new Color(.337f,.158f,.18f);
  else if(hair)tint=new Color(.987f,.953f,.928f);
  else if(wing)tint=new Color(.972f,.945f,.897f);
  else if(lash)tint=new Color(.56f,.48f,.50f);
  else if(skinMat)tint=new Color(.986f,.982f,.949f);
  else if(coat)tint=new Color(.926f,.895f,.876f);
  if(mat.HasProperty("_Color"))mat.SetColor("_Color",tint);
  if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",tint);
  Prop(mat,"_Cull",line||glint?2:0);Prop(mat,"_ZWrite",1);
  Prop(mat,"_LightMinLimit",jewel?.93f:iris?.54f:wing?.51f:skinMat?.49f:hair?.43f:.34f);Prop(mat,"_LightMaxLimit",jewel?1.08f:1.02f);
  Prop(mat,"_AsUnlit",jewel?.78f:line?.87f:glint?.58f:iris?.41f:wing?.24f:skinMat?.22f:hair?.17f:.09f);
  Prop(mat,"_MonochromeLighting",jewel?.88f:wing?.78f:skinMat?.72f:.39f);
  Prop(mat,"_UseShadow",line||iris||jewel||lash||glint||n.Contains("_mouth")?0:1);
  Prop(mat,"_ShadowStrength",skinMat?.68f:.96f);
  Prop(mat,"_ShadowBorder",faceMat?.25f:hair?.52f:.55f);
  Prop(mat,"_ShadowBlur",hair?.014f:.019f);Prop(mat,"_ShadowEnvStrength",0);
  Prop(mat,"_Shadow2ndBorder",.18f);Prop(mat,"_Shadow2ndBlur",.04f);
  if(mat.HasProperty("_ShadowBorderColor"))mat.SetColor("_ShadowBorderColor",Color.black);
  Prop(mat,"_ShadowBorderRange",.001f);
  Color shade=skinMat?new Color(.78f,.58f,.55f,1):hair?new Color(.60f,.655f,.845f,1):wing?new Color(.70f,.65f,.62f,1):new Color(.47f,.37f,.37f,1);
  if(mat.HasProperty("_ShadowColor"))mat.SetColor("_ShadowColor",shade);
  if(mat.HasProperty("_Shadow2ndColor"))mat.SetColor("_Shadow2ndColor",new Color(.34f,.26f,.34f,skinMat?0:.26f));

  return mat;
 }
 void Load(BinaryReader r,Dictionary<string,Transform> map){
  if(new string(r.ReadChars(4))!="CBP2")throw new InvalidDataException("CBP2 expected");
  int nb=Count(r,255);var bones=new Transform[nb];var bind=new Matrix4x4[nb];
  for(int i=0;i<nb;i++){string n=Str(r);if(!map.TryGetValue(n,out bones[i]))throw new Exception("Missing "+n);
   for(int j=0;j<16;j++)bind[i][j/4,j%4]=r.ReadSingle();}
  int nv=Count(r,500000);var vert=new Vector3[nv];var norm=new Vector3[nv];var uv=new Vector2[nv];var bw=new BoneWeight[nv];
  for(int i=0;i<nv;i++){
   vert[i]=Vec(r);norm[i]=Vec(r);uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle());
   bw[i]=new BoneWeight{boneIndex0=r.ReadByte(),boneIndex1=r.ReadByte(),boneIndex2=r.ReadByte(),boneIndex3=r.ReadByte(),weight0=r.ReadSingle(),weight1=r.ReadSingle(),weight2=r.ReadSingle(),weight3=r.ReadSingle()};
   if(Math.Max(Math.Max(bw[i].boneIndex0,bw[i].boneIndex1),Math.Max(bw[i].boneIndex2,bw[i].boneIndex3))>=nb)throw new InvalidDataException("bone");
  }
  var mesh=new Mesh();owned.Add(mesh);mesh.name="BP wardrobe";if(nv>65534)mesh.indexFormat=IndexFormat.UInt32;
  mesh.vertices=vert;mesh.normals=norm;mesh.uv=uv;mesh.boneWeights=bw;mesh.bindposes=bind;
  int nm=Count(r,128);var mats=new Material[nm];mesh.subMeshCount=nm;
  for(int i=0;i<nm;i++){
   mats[i]=Make(Str(r),Blob(r,32000000),Blob(r,8000000));
   int nt=Count(r,3000000);var tri=new int[nt];for(int j=0;j<nt;j++)tri[j]=Count(r,nv-1);
   mesh.SetTriangles(tri,i,false);
  }
  int ns=Count(r,64);for(int i=0;i<ns;i++){
   string n=Str(r);int count=Count(r,nv);var dv=new Vector3[nv];
   for(int j=0;j<count;j++)dv[Count(r,nv-1)]=Vec(r);
   mesh.AddBlendShapeFrame(n,100,dv,null,null);shapes[n]=i;
  }
  mesh.RecalculateBounds();mesh.RecalculateTangents();
  BindGlance(bones,map);skin.bones=bones;skin.rootBone=map["Character_Hips"];skin.sharedMesh=mesh;skin.sharedMaterials=mats;surfaces=mats;RoomTones();
 }
}}

