using System;using System.IO;using System.IO.Compression;using System.Linq;using System.Collections.Generic;using System.Windows;using System.Windows.Media;using System.Windows.Media.Media3D;using System.Windows.Media.Imaging;using System.Web.Script.Serialization;using System.Globalization;using System.Reflection;
using System.Collections;
using D=System.Collections.Generic.Dictionary<string,object>;
partial class Rig {
 public static JavaScriptSerializer J=new JavaScriptSerializer{MaxJsonLength=16000000,RecursionLimit=75};
 public Model3DGroup root=new Model3DGroup();public string name;public bool builtin;public double span;public Point3D center;
 class Bone {public Model3DGroup group=new Model3DGroup(); public Point3D p;public Vector3D r;public MatrixTransform3D transform=new MatrixTransform3D();public string parent,id;public bool used;public Track[] tracks;}
 Dictionary<string,Bone> nodes=new Dictionary<string,Bone>();static object Get(object d,string k){var m=d as D;return m!=null&&m.ContainsKey(k)?m[k]:null;}static readonly object[] Empty=new object[0];static IList Arr(object a){return a as IList??Empty;}static object First(object a){var list=Arr(a);return list.Count==0?null:list[0];}static double N(object o){if(o==null)return 0;if(o is int||o is double||o is decimal||o is long){double n=Convert.ToDouble(o);return Math.Abs(n)<1e6?n:0;}double v;return double.TryParse(Convert.ToString(o,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out v)&&Math.Abs(v)<1e6?v:0;}static Vector3D V(object o){var a=Arr(o);return a.Count>=3?new Vector3D(N(a[0]),N(a[1]),N(a[2])):new Vector3D();}static Point3D P(object o){return (Point3D)V(o);}static byte[] Read(Stream s){using(s)using(var ms=new MemoryStream()){var a=new byte[8192];int n;while((n=s.Read(a,0,a.Length))>0){if(ms.Length+n>15000000)throw new Exception("资源超过 15 MB");ms.Write(a,0,n);}return ms.ToArray();}}
 static D Json(byte[] b){return J.Deserialize<D>(System.Text.Encoding.UTF8.GetString(b).TrimStart('\ufeff'));}
 static Matrix3D Rot(Point3D p,Vector3D r){var m=Matrix3D.Identity;if(r.X!=0)m.RotateAt(new Quaternion(new Vector3D(1,0,0),-r.X),p);if(r.Y!=0)m.RotateAt(new Quaternion(new Vector3D(0,1,0),r.Y),p);if(r.Z!=0)m.RotateAt(new Quaternion(new Vector3D(0,0,1),-r.Z),p);return m;}
 static Material Mat(byte[] png){if(png==null)return new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(205,217,245)));var bmp=new BitmapImage();bmp.BeginInit();bmp.StreamSource=new MemoryStream(png);bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.DecodePixelWidth=0;bmp.EndInit();bmp.Freeze();var brush=new ImageBrush(bmp){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,bmp.Width,bmp.Height),ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1),TileMode=TileMode.Tile};RenderOptions.SetBitmapScalingMode(brush,BitmapScalingMode.NearestNeighbor);brush.Freeze();return new DiffuseMaterial(brush);}
 static void Attach(Model3DGroup g,MeshGeometry3D mesh,Material mat){if(mesh.Positions.Count==0)return;mesh.Freeze();var obj=new GeometryModel3D(mesh,mat);obj.BackMaterial=mat;obj.Freeze();g.Children.Add(obj);}
 public bool layered; public Rig(string file,string image=null){external=!String.IsNullOrEmpty(file);D extras=null;builtin=String.IsNullOrEmpty(file);name=builtin?"白雪 · Yuki":Path.GetFileNameWithoutExtension(file);byte[] geo=null,texture=null;
 if(!builtin&&file.EndsWith(".obj",StringComparison.OrdinalIgnoreCase))Obj(file);
 else {if(!builtin&&file.EndsWith(".json",StringComparison.OrdinalIgnoreCase)){geo=Read(File.OpenRead(file));if(image!=null)texture=Read(File.OpenRead(image));}
 else using(var zip=new ZipArchive(builtin?Assembly.GetExecutingAssembly().GetManifestResourceStream("pet.zip"):File.OpenRead(file),ZipArchiveMode.Read)){
 var manifest=zip.Entries.FirstOrDefault(e=>e.Name.Equals("ysm.json",StringComparison.OrdinalIgnoreCase));if(manifest==null)throw new Exception("没有找到 ysm.json，请使用未加密的 YSM 模型包。");var data=Json(Read(manifest.Open()));var dir=manifest.FullName.Substring(0,manifest.FullName.Length-manifest.Name.Length);var player=Get(Get(data,"files"),"player");Func<object,byte[]> load=path=>{string key=dir+Convert.ToString(path).Replace('\\','/').TrimStart('/');var entry=zip.Entries.FirstOrDefault(e=>string.Equals(e.FullName.Replace('\\','/'),key,StringComparison.OrdinalIgnoreCase));return entry==null?null:Read(entry.Open());};geo=load(Get(Get(player,"model"),"main")??"models/main.json");texture=SelectSkin(data,player,load);if(texture==null)throw new Exception("没有找到可读的主贴图。请检查压缩包内的 PNG 与材质路径。");if(geo==null)throw new Exception("缺少主模型文件。请使用 YSM spec 2 压缩包。");if(builtin)extras=(D)Json(load("animations/extra.animation.json"))["animations"];}
 Build(Json(geo),Mat(texture));Map();layered=external&&Find("LeftEyeBall")!=null&&Find("RightEyeBall")!=null&&Find("LeftEyelid4")!=null&&Find("RightEyelid4")!=null;if(external&&builtin){using(var original=new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("pet.zip"),ZipArchiveMode.Read)){extras=(D)Json(Read(original.GetEntry("animations/extra.animation.json").Open()))["animations"];builtin=true;}}}
 if(builtin)CompileClips(extras);Animate(0,0,0,0,false);var bounds=root.Bounds;span=Math.Max(bounds.SizeY,Math.Max(bounds.SizeX,bounds.SizeZ));if(bounds.IsEmpty||span<.001)throw new Exception("未找到可显示的几何体。");FitBody(bounds);nodes.Clear();}
 void Obj(string path){if(new FileInfo(path).Length>15000000)throw new Exception("OBJ 文件过大。 ");var m=new MeshGeometry3D();foreach(var line in File.ReadLines(path)){var a=line.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);if(a.Length<4)continue;if(a[0]=="v")m.Positions.Add(new Point3D(N(a[1]),N(a[2]),-N(a[3])));if(a[0]=="f"){int[] f=a.Skip(1).TakeWhile(x=>!x.StartsWith("#")).Select(x=>int.Parse(x.Split('/')[0])).Select(i=>i<0?m.Positions.Count+i:i-1).ToArray();if(f.Any(i=>i<0||i>=m.Positions.Count))throw new Exception("OBJ 索引错误");for(int j=2;j<f.Length;j++){m.TriangleIndices.Add(f[0]);m.TriangleIndices.Add(f[j]);m.TriangleIndices.Add(f[j-1]);}}if(m.TriangleIndices.Count>450000)throw new Exception("模型超过 15 万个三角面");}if(m.TriangleIndices.Count==0)throw new Exception("未找到 OBJ 面");Attach(root,m,Mat(null));}
 static int[][] faces={new[]{3,2,1,0},new[]{6,7,4,5},new[]{7,3,0,4},new[]{2,6,5,1},new[]{7,6,2,3},new[]{0,1,5,4}};static string[] dirs={"north","south","west","east","up","down"};
 void Build(D data,Material mat){var g=First(Get(data,"minecraft:geometry"));var desc=Get(g,"description");var w=Math.Max(1,N(Get(desc,"texture_width")));var h=Math.Max(1,N(Get(desc,"texture_height")));int count=0;
 foreach(var b in Arr(Get(g,"bones"))){var n=(string)Get(b,"name");var bone=new Bone{id=n,parent=(string)Get(b,"parent"),p=P(Get(b,"pivot")),r=V(Get(b,"rotation"))};nodes.Add(n,bone);if(nodes.Count>1500)throw new Exception("骨骼过多");bone.group.Transform=bone.transform;
  var cubes=Arr(Get(b,"cubes"));if(cubes.Count==0)continue;
  count+=cubes.Count;if(count>8000)throw new Exception("模型超过 8000 方块");
  int cap=24*cubes.Count;
  var m=new MeshGeometry3D{Positions=new Point3DCollection(cap),TextureCoordinates=new PointCollection(cap),TriangleIndices=new Int32Collection(36*cubes.Count)};
  var v=new Point3D[8];var masks=builtin?Occluded(cubes):null;
  for(int index=0;index<cubes.Count;index++){
  var c=cubes[index];int skip=masks==null?0:masks[index];if(skip==63)continue;
  var p=P(Get(c,"origin"));var size=V(Get(c,"size"));double inf=N(Get(c,"inflate"));var r=Rot(P(Get(c,"pivot")),V(Get(c,"rotation")));for(int j=0;j<8;j++){bool x=j%4==1||j%4==2;v[j]=r.Transform(p+new Vector3D(x?size.X+inf:-inf,j%4>=2?size.Y+inf:-inf,j>=4?size.Z+inf:-inf));}
 var uv=Get(c,"uv");var pair=Arr(uv);double X=size.X,Y=size.Y,Z=size.Z;
 for(int i=0;i<6;i++){if((skip&(1<<i))!=0)continue;var side=Get(uv,dirs[i]);if(uv is D&&side==null)continue;var a=Arr(Get(side,"uv"));var s=Arr(Get(side,"uv_size"));double u=0,t=0,du=1,dt=1;if(pair.Count>=2){u=N(pair[0])+(i==1?2*Z+X:i==2?0:i==3||i==5?Z+X:Z);t=N(pair[1])+(i<4?Z:0);du=i==2||i==3?Z:X;dt=i<4?Y:Z;}else if(a.Count>=2){u=N(a[0]);t=N(a[1]);if(s.Count>=2){du=N(s[0]);dt=N(s[1]);}}if(du==0||dt==0)continue;bool flip=Object.Equals(Get(c,"mirror")??Get(b,"mirror"),true);if(flip){u+=du;du=-du;}int start=m.Positions.Count;for(int j=0;j<4;j++){m.Positions.Add(v[faces[i][j]]);m.TextureCoordinates.Add(new Point((u+(j==1||j==2?du:0))/w,(t+(j>=2?dt:0))/h));}foreach(int j in Quad)m.TriangleIndices.Add(start+j);}}
  Attach(bone.group,m,mat);bone.used=m.Positions.Count>0;
  ((D)b).Remove("cubes");
  }
  foreach(var b in nodes.Values){
   Bone curr=b;int level=0;
   while(curr.parent!=null&&nodes.TryGetValue(curr.parent,out curr)){
    if(++level>100)throw new Exception("Invalid bone hierarchy");
    if(b.used)curr.used=true;
   }
  }
  var active=new List<Bone>();
  foreach(var b in nodes.Values){
   if(!b.used)continue;
   Bone parent;var group=b.parent!=null&&nodes.TryGetValue(b.parent,out parent)?parent.group:root;
   group.Children.Add(b.group);active.Add(b);
  }
  bones=active.ToArray();
 }
 // Only remove fully covered faces between opaque cubes of the same bundled bone.
 static readonly int[] Quad={0,1,2,0,2,3};
 struct Box {public double x,y,z,X,Y,Z;public bool valid;}
 static byte[] Occluded(IList cubes){
  var boxes=new Box[cubes.Count];var hidden=new byte[cubes.Count];
  for(int i=0;i<boxes.Length;i++){
   object c=cubes[i];if(Get(c,"rotation")!=null||N(Get(c,"inflate"))!=0)continue;
   var uv=Get(c,"uv") as D;if(uv==null||uv.Count!=6)continue;
   var p=P(Get(c,"origin"));var d=V(Get(c,"size"));
   boxes[i]=new Box{x=p.X,y=p.Y,z=p.Z,X=p.X+d.X,Y=p.Y+d.Y,Z=p.Z+d.Z,valid=d.X>0&&d.Y>0&&d.Z>0};
  }
  const double eps=1e-8;
  for(int i=0;i<boxes.Length;i++){
   var a=boxes[i];if(!a.valid)continue;int mask=0;
   for(int j=0;j<boxes.Length&&mask!=63;j++){
    if(i==j)continue;var b=boxes[j];if(!b.valid||a.Y<b.y-eps||b.Y<a.y-eps)continue;
    bool x=b.x<=a.x+eps&&b.X>=a.X-eps,y=b.y<=a.y+eps&&b.Y>=a.Y-eps,z=b.z<=a.z+eps&&b.Z>=a.Z-eps;
    if(x&&y){if(b.z<a.z-eps&&b.Z>=a.z-eps)mask|=1;if(b.Z>a.Z+eps&&b.z<=a.Z+eps)mask|=2;}
    if(y&&z){if(b.x<a.x-eps&&b.X>=a.x-eps)mask|=4;if(b.X>a.X+eps&&b.x<=a.X+eps)mask|=8;}
    if(x&&z){if(b.Y>a.Y+eps&&b.y<=a.Y+eps)mask|=16;if(b.y<a.y-eps&&b.Y>=a.y-eps)mask|=32;}
   }
   hidden[i]=(byte)mask;
  }
  return hidden;
 }
 struct Key : IComparable<Key>{
  public double time;public Vector3D v;
  public int CompareTo(Key other){return time.CompareTo(other.time);}
 }
 struct Track{public Key[] rotation,position;}
 static Key[] Parse(object obj){
  if(obj==null)return null;var d=obj as D;
  if(d==null)return new[]{new Key{v=V(obj)}};if(d.Count==0)return null;
  var keys=new Key[d.Count];int i=0;
  foreach(var pair in d)keys[i++]=new Key{time=N(pair.Key),v=V(Get(pair.Value,"post")??pair.Value)};
  Array.Sort(keys);return keys;
 }
 static Vector3D Sample(Key[] keys,double frame){
  if(keys==null)return new Vector3D();int lo=0,hi=keys.Length-1;
  if(double.IsNaN(frame)||frame<=keys[0].time)return keys[0].v;
  if(frame>=keys[hi].time)return keys[hi].v;
  while(hi-lo>1){int m=(hi+lo)/2;if(keys[m].time<=frame)lo=m;else hi=m;}
  Key a=keys[lo],b=keys[hi];return a.v+(b.v-a.v)*((frame-a.time)/(b.time-a.time));
 }
 Bone[] bones=new Bone[0];readonly double[] durations=new double[8];readonly int[] expressions=new int[8];
 void CompileClips(D extras){
  for(int i=0;i<8;i++){
   var clip=Get(extras,"extra"+i);durations[i]=N(Get(clip,"animation_length"));expressions[i]=-1;
   var channels=Get(clip,"bones");
   for(int j=0;j<6;j++)if(N(Get(Get(channels,"Face"+j),"scale"))==1)expressions[i]=j;
   foreach(var b in bones){
    var ch=Get(channels,b.id);if(ch==null)continue;
    var track=new Track{rotation=Parse(Get(ch,"rotation")),position=Parse(Get(ch,"position"))};
    if(track.rotation==null&&track.position==null)continue;
    if(b.tracks==null)b.tracks=new Track[8];b.tracks[i]=track;
   }
  }
 }
 public double Duration(int i){return i>=0&&i<durations.Length?durations[i]:0;}
 // NaN keeps legacy time/bool controls until an explicit value is supplied.
 public double WalkPhase=double.NaN,WalkWeight=double.NaN;
 const double Deg=180/Math.PI;
 struct Stride {public double hip,knee,ankle;}
 // Local forward is -Z. Solve hip/knee against the ankle target, then roll the sole.
 static Stride Foot(double swing,double reach,double drop,double w){
  if(w==0)return new Stride();
  const double thigh=9.45,shin=9.2;
  double rise=Math.Max(0,swing),lift=rise*rise*(1.52+.4*reach)*w*w;
  double height=thigh+shin-drop-lift,z=4.65*reach*w;
  double cosK=(height*height+z*z-thigh*thigh-shin*shin)/(2*thigh*shin);
  double k=Math.Acos(Math.Max(-1,Math.Min(1,cosK)));
  double hip=Math.Atan2(z,height)-Math.Atan2(shin*Math.Sin(k),thigh+shin*Math.Cos(k));
  double roll=rise*w*(4+13*reach);
  return new Stride{hip=hip*Deg,knee=k*Deg,ankle=roll-(hip+k)*Deg};
 }
   double previous=-1,coat,coatRate,cord,cordRate,side,sideRate;
  static void Follow(ref double x,ref double v,double goal,double k,double damper,double dt,double limit){
   while(dt>0){double h=Math.Min(dt,.008);v+=h*(k*(goal-x)-damper*v);x+=h*v;dt-=h;}
   if(Math.Abs(x)>limit){x=Math.Sign(x)*limit;v=0;}
  }
  public void Animate(double time,int face,int action,double frame,bool walk){
  if(action<0||action>=8)action=0;
  double w=double.IsNaN(WalkWeight)?(walk?1:0):Math.Max(0,Math.Min(1,WalkWeight));
  double phase=double.IsNaN(WalkPhase)||double.IsInfinity(WalkPhase)?time*7:WalkPhase;
  double s=Math.Sin(phase),c=Math.Cos(phase),sway=s*w,pulse=(s*s-c*c)*w;
  double drop=(.14+.59*c*c)*w*w,arm=(c*.98+s*.19)*w;
  var left=Foot(s,c,drop,w);var right=Foot(-s,-c,drop,w);
  int exp=action>0&&expressions[action]>=0?expressions[action]:face;
  bool blink=exp==0&&time%4.1>3.95;if(blink)exp=4;
  Eyes(exp);double breath=Math.Sin(time*2.1);
   double dt=previous<0||time<previous?0:Math.Min(.14,time-previous);previous=time;
   double impulse=action>0?Math.Sin(2*Math.PI*frame/Math.Max(.25,Duration(action)))*(action==5?1.0:.42):0;
   Follow(ref coat,ref coatRate,.019*breath+.035*pulse+.048*impulse,168,24,dt,.067);
   Follow(ref cord,ref cordRate,.14*pulse+.035*breath+.18*impulse,105,9,dt,.22);
   Follow(ref side,ref sideRate,.115*sway+.12*impulse,77,8,dt,.16);
  foreach(var b in bones){
   string n=b.id;var rot=b.r;var pos=new Vector3D();bool hide=false;
   if(builtin){
    if(b.tracks!=null){Track tr=b.tracks[action];rot+=Sample(tr.rotation,frame);pos+=Sample(tr.position,frame);}
    if(original&&n.Length==5&&n[0]=='F'&&n.StartsWith("Face",StringComparison.Ordinal))hide=n[4]-'0'!=exp;
    if(n=="CoatFront"){pos.Y+=coat;pos.Z-=coat*.36;}
     if(n.Length==7&&n.StartsWith("Braid",StringComparison.Ordinal)){
      int i=10*(n[5]-'0')+n[6]-'0';double u=i/12.0,weight=Math.Sin(Math.PI*u),pin=Math.Max(0,1-i*.25);
      pos.Y+=coat*pin+cord*weight;pos.Z-=coat*.36*pin+side*weight*.36;pos.X+=side*weight*.52;
     }
     switch(n){
     case "SleepZ":hide=exp!=4||blink;break;
     case "Root":pos.X-=.29*sway;pos.Y-=drop;break;
     case "LeftLeg":rot.X+=simple?14*arm:left.hip;break;
     case "RightLeg":rot.X+=simple?-14*arm:right.hip;break;
     case "LeftLowerLeg":rot.X+=left.knee;break;
     case "RightLowerLeg":rot.X+=right.knee;break;
     case "LeftFoot":rot.X+=left.ankle;break;
     case "RightFoot":rot.X+=right.ankle;break;
     case "LeftArm":rot.X-=16*arm;rot.Z+=3*w;break;
     case "RightArm":rot.X+=16*arm;rot.Z-=3*w;break;
     case "LeftForeArm":rot.X-=8*w+5*arm;break;
     case "RightForeArm":rot.X-=8*w-5*arm;break;
     case "LeftHand":rot.X-=2*sway;break;
     case "RightHand":rot.X+=2*sway;break;
     case "Skirt":rot.Y-=2.6*arm;rot.Z-=1.3*sway;break;
     case "UpBody":pos.Y+=.135*breath*(1-.55*w);rot.X+=2.9*w+.72*pulse;rot.Z+=1.5*sway;rot.Y+=4.3*arm;break;
     case "Head":if(action==0){rot.Y+=5*Math.Sin(.86*time)*(1-.82*w);rot.Z+=2.4*breath*(1-.8*w);}rot.Y-=3.5*arm;rot.Z-=1.1*sway;rot.X-=2.2*w+.5*pulse;break;
     case "Tuft":rot.Z+=6*breath+3.8*arm;rot.X+=4*pulse;break;
     case "LongHair":rot.X+=2+2*breath+4.8*w+1.6*pulse;rot.Z+=1.65*arm;break;
     case "Tips":rot.Z+=3*Math.Sin(time*1.9)+3.2*arm+2.8*sway;rot.X+=2.1*w*Math.Sin(2*phase-.5);break;
    }
   }
   if(!original)pos*=scaleFactor;
    var m=Rot(b.p,rot);m.Translate(pos);
    if(layered&&n.Contains("Eyelid")&&n[n.Length-1]>='1'&&n[n.Length-1]<='4'){
     int level=exp==4||exp==1||exp==2&&n.StartsWith("Left")?4:exp==3?2:0;
     if(blink)level=Math.Min(4,1+(int)(Math.Min(time%4.1-3.95,4.1-time%4.1)*100));
     if(n[n.Length-1]-'0'==level&&!repair)m.ScaleAt(new Vector3D(1,1,4),b.p);else hide=true;
    }
    if(layered&&repair&&n.EndsWith("EyeBall"))hide=true;
    if(!layered&&external&&!original&&(n=="LeftEyelid"||n=="RightEyelid")){if(repair)hide=true;else if(exp==1||exp==4||exp==2&&n=="LeftEyelid"||exp==3)m.ScaleAt(new Vector3D(1,exp==3?.6:.11,1),b.p);}
    if(hide)m.Scale(new Vector3D());
   if(b.transform.Matrix!=m)b.transform.Matrix=m;
  }
 }
}

 