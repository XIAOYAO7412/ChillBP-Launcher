using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
class Portrait {
 const int W=660,H=832;
 struct Point {public double x,y,z,u,v,l;}
 class Tex{
  public int w=1,h=1;public uint[] data={0xffffffff};
  public Tex(byte[] bytes){
   if(bytes.Length==0)return;
   using(var ms=new MemoryStream(bytes)){
    var bmp=new PngBitmapDecoder(ms,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnLoad).Frames[0];
    w=bmp.PixelWidth;h=bmp.PixelHeight;if(w>8192||h>8192)throw new InvalidDataException();
    data=new uint[w*h];
    new FormatConvertedBitmap(bmp,PixelFormats.Bgra32,null,0).CopyPixels(data,w*4,0);
   }
  }
  public uint At(double u,double v){
   int i=(int)((u-Math.Floor(u))*w)%w,j=(int)((v-Math.Floor(v))*h)%h;
   return data[(h-1-j)*w+i];
  }
 }
 static int N(BinaryReader r,int max){int i=r.ReadInt32();if(i<0||i>max)throw new InvalidDataException();return i;}
 static byte[] Blob(BinaryReader r){return r.ReadBytes(N(r,32000000));}
 static string Text(BinaryReader r){return Encoding.UTF8.GetString(Blob(r));}
 public BitmapSource image;
 public string stats;
 public bool blink;
 public Portrait(byte[] model,double angle){
  uint[] pixels=new uint[W*H];double[] depth=Enumerable.Repeat(-10d,W*H).ToArray();
  using(var r=new BinaryReader(new MemoryStream(model))){
   if(Encoding.ASCII.GetString(r.ReadBytes(4))!="CBP2")throw new InvalidDataException();
   int bones=N(r,255);
   for(int i=0;i<bones;i++){Text(r);r.BaseStream.Position+=64;}
   int count=N(r,500000);var p=new Point[count];double cs=Math.Cos(angle),sn=Math.Sin(angle);
   for(int i=0;i<count;i++){
    double x=r.ReadSingle(),y=r.ReadSingle(),z=r.ReadSingle();
    double nx=r.ReadSingle(),ny=r.ReadSingle(),nz=r.ReadSingle();
    p[i]=new Point{x=W*.5-795*(x*cs-z*sn),y=H*.5-795*(y-1.29),z=z*cs+x*sn,u=r.ReadSingle(),v=r.ReadSingle(),l=.42*nx+.69*ny+.58*nz};
    r.BaseStream.Position+=20;
   }
   int nm=N(r,128);Tex atlas=null;
   for(int i=0;i<nm;i++){
    string n=Text(r);byte[] b=Blob(r),mask=Blob(r);
    int nt=N(r,3000000);
    if(n.IndexOf("outline",StringComparison.OrdinalIgnoreCase)>=0||n=="BP_HairGlint"){r.BaseStream.Position+=4L*nt;continue;}
    Tex t=b.Length==0&&n.StartsWith("BP_")?atlas:new Tex(b);
    if(n.Contains("_bdu_mdn_"))atlas=t;
    Tex clip=n.Contains("eyelash")&&mask.Length>0?new Tex(mask):null;
    double baseShade=n.Contains("_bdu_mdn_")?.77:n.Contains("_brw_")?.55:.97;
    for(int k=0;k<nt;k+=3){
     var a=p[r.ReadInt32()];var d=p[r.ReadInt32()];var e=p[r.ReadInt32()];
     double dx=d.x-a.x,dy=d.y-a.y,ex=e.x-a.x,ey=e.y-a.y,area=dx*ey-ex*dy;
     if(Math.Abs(area)<.0001)continue;
     int left=Math.Max(0,(int)Math.Min(a.x,Math.Min(d.x,e.x))),right=Math.Min(W-1,(int)Math.Max(a.x,Math.Max(d.x,e.x)));
     int top=Math.Max(0,(int)Math.Min(a.y,Math.Min(d.y,e.y))),bottom=Math.Min(H-1,(int)Math.Max(a.y,Math.Max(d.y,e.y)));
     for(int y=top;y<=bottom;y++)for(int x=left;x<=right;x++){
      double m=((x-a.x)*ey-(y-a.y)*ex)/area,q=(dx*(y-a.y)-dy*(x-a.x))/area,s=1-m-q;
      if(m<0||q<0||s<0)continue;
      double z=s*a.z+m*d.z+q*e.z;int id=y*W+x;
      if(z<depth[id])continue;
      double u=s*a.u+m*d.u+q*e.u,v=s*a.v+m*d.v+q*e.v;
      if(clip!=null&&((clip.At(u,v)>>16)&255)<115)continue;
      uint c=t.At(u,v);double l=baseShade*(s*a.l+m*d.l+q*e.l<.13?.731:1);
      pixels[id]=0xff000000|((uint)(((c>>16)&255)*l)<<16)|((uint)(((c>>8)&255)*l)<<8)|(uint)((c&255)*l);
      depth[id]=z;
     }
    }
   }
   int ns=N(r,64);for(int i=0;i<ns;i++){if(Text(r)=="Blink")blink=true;int n=N(r,count);r.BaseStream.Position+=16L*n;}
   stats=bones+" 骨骼    /    "+nm+" 材质    /    "+ns+" 形态";
  }
  for(int i=W;i<pixels.Length-W;i++){
   if(depth[i]<-9)continue;
   if(depth[i]-Math.Min(Math.Min(depth[i+1],depth[i-1]),Math.Min(depth[i-W],depth[i+W]))>.019)pixels[i]=0xff393649;
  }
  image=BitmapSource.Create(W,H,96,96,PixelFormats.Bgra32,null,pixels,W*4);image.Freeze();
 }
}
