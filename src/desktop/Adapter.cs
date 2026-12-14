using System;using System.Linq;using System.IO;using System.Collections;using System.Collections.Generic;using System.Windows.Media;using System.Windows.Media.Media3D;
partial class Rig {
 public bool external,legs,arms,original,hasEyes,repair,simple;
 public double eyeHeight=.32,eyeSpacing=.235,eyeDepth=.04,scaleFactor=1;
 public double floorY,bodyHeight,extent;
 Bone head;Rect3D headBox;Model3DGroup[] lids=new Model3DGroup[2];
 static string Clean(string s){return new string(s.ToLowerInvariant().Where(Char.IsLetterOrDigit).ToArray()).Replace("mixamorig","");}
 void Bind(string target,params string[] aliases){
  foreach(var alias in new[]{target}.Concat(aliases))foreach(var b in bones)if(Clean(b.id)==Clean(alias)){b.id=target;return;}
 }
 Bone Find(string n){return Array.Find(bones,b=>b.id==n);}
 void Map(){
  original=nodes.ContainsKey("Face5")&&nodes.ContainsKey("SleepZ")&&nodes.ContainsKey("Tuft")&&nodes.ContainsKey("Tips");
  Bind("Head","头","头部","bipedHead","AllHead","头骨");Bind("Root","根","根骨骼","全身","master","AllBody");Bind("UpBody","UpperBody","Body","torso","上半身","身体","躯干","chest","spine");
  foreach(string side in new[]{"Left","Right"}){string c=side=="Left"?"左":"右",l=side.Substring(0,1);
   Bind(side+"Arm",side+"UpperArm","arm"+l,"upperarm"+l,l+"arm",c+"臂",c+"手臂",c+"上臂",c+"大臂","biped"+side+"Arm");
   Bind(side+"ForeArm",side+"LowerArm","forearm"+l,"lowerarm"+l,c+"前臂",c+"小臂");
   Bind(side+"Leg",side+"UpperLeg",side+"Thigh",side+"UpLeg","thigh"+l,"leg"+l,l+"leg",c+"腿",c+"大腿","biped"+side+"Leg");
   Bind(side+"LowerLeg",side+"Shin",side+"Calf","shin"+l,"calf"+l,c+"小腿");
   Bind(side+"Foot","foot"+l,c+"脚",c+"足",side+"Shoe");
  }
  legs=Find("LeftLeg")!=null&&Find("RightLeg")!=null;arms=Find("LeftArm")!=null&&Find("RightArm")!=null;head=Find("Head");
  simple=Find("LeftLowerLeg")==null||Find("RightLowerLeg")==null;
  if(!builtin&&(arms||legs||head!=null))builtin=true;
  if(head!=null&&!original){
   foreach(var obj in head.group.Children.OfType<GeometryModel3D>())headBox=Big(headBox,obj.Bounds);
   if(headBox.SizeX<.01)headBox=head.group.Bounds;
   if(headBox.SizeX>.01&&headBox.SizeY>.01){hasEyes=true;for(int i=0;i<2;i++){var eye=lids[i]=new Model3DGroup();head.group.Children.Add(eye);}}
  }
 }
 static Rect3D Big(Rect3D a,Rect3D b){return a.SizeX*a.SizeY*a.SizeZ>b.SizeX*b.SizeY*b.SizeZ?a:b;}
 void FitBody(Rect3D bounds){
  var feet=Rect3D.Empty;
  foreach(string side in new[]{"Right","Left"}){var b=Find(side+"Foot")??Find(side+"LowerLeg")??Find(side+"Leg");if(b==null)continue;var r=b.group.Bounds;Bone parent;while(b.parent!=null&&nodes.TryGetValue(b.parent,out parent)){r=parent.transform.TransformBounds(r);b=parent;}if(!r.IsEmpty)feet.Union(r);}
  if(feet.IsEmpty)feet=bounds;
  floorY=feet.Y;double cx=feet.X+feet.SizeX*.5,cz=feet.Z+feet.SizeZ*.5;
  bodyHeight=Math.Max(.01,bounds.Y+bounds.SizeY-floorY);extent=Math.Max(Math.Max(cx-bounds.X,bounds.X+bounds.SizeX-cx),Math.Max(cz-bounds.Z,bounds.Z+bounds.SizeZ-cz));
  center=new Point3D(cx,floorY+bodyHeight*.5,cz);scaleFactor=original?1:bodyHeight/43.4;
 }
 void Eyes(int exp){if(!hasEyes)return;for(int i=0;i<2;i++){
  var eye=lids[i];if(!repair){if(eye.Children.Count>0)eye.Children.Clear();continue;}
  bool closed=exp==1||exp==4||exp==2&&i==1;
  if(eye.Children.Count!=(closed?1:5)){
   eye.Children.Clear();if(closed)Patch(eye,-.52,-.1,1.04,.17,0,0x353351);else{
    Patch(eye,-.50,-.38,1,.76,0,0xfffcfa);Patch(eye,-.32,-.4,.64,.78,-.01,0x446eca);Patch(eye,-.18,-.21,.36,.53,-.02,0x223264);Patch(eye,-.53,.29,1.06,.15,-.03,0x272440);Patch(eye,-.22,.04,.16,.17,-.04,0xffffff);
   }
  }
  var t=Matrix3D.Identity;double w=headBox.SizeX*.225;t.Scale(new Vector3D(w,w*(exp==3?.6:1),w));t.Translate(new Vector3D(headBox.X+headBox.SizeX*(.5+(i==0?-1:1)*eyeSpacing),headBox.Y+headBox.SizeY*eyeHeight,headBox.Z-eyeDepth*headBox.SizeX));if(eye.Transform.Value!=t)eye.Transform=new MatrixTransform3D(t);
 }}
 static void Patch(Model3DGroup g,double x,double y,double w,double h,double z,int rgb){var m=new MeshGeometry3D();m.Positions.Add(new Point3D(x,y,z));m.Positions.Add(new Point3D(x,y+h,z));m.Positions.Add(new Point3D(x+w,y+h,z));m.Positions.Add(new Point3D(x+w,y,z));foreach(int i in new[]{0,1,2,0,2,3})m.TriangleIndices.Add(i);Attach(g,m,new DiffuseMaterial(new SolidColorBrush(Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb))));}
 static string TexPath(object t){return (Get(t,"texture")??Get(t,"path")??Get(t,"file")??t) as string;}
 static byte[] SelectSkin(object data,object player,Func<object,byte[]> load){var value=Get(player,"texture");var desired=Convert.ToString(Get(Get(data,"properties"),"default_texture"));var options=new List<string>();if(value is string)options.Add((string)value);else if(value is Dictionary<string,object>){var map=(Dictionary<string,object>)value;if(map.ContainsKey(desired))options.Add(TexPath(map[desired]));foreach(var v in map.Values)options.Add(TexPath(v));}else foreach(var t in Arr(value))options.Add(TexPath(t));foreach(var path in options.Where(x=>!String.IsNullOrEmpty(x)).OrderByDescending(x=>String.Equals(Path.GetFileNameWithoutExtension(x),desired,StringComparison.OrdinalIgnoreCase))){var bytes=load(path);if(bytes!=null)return bytes;}return load("textures/default.png");}
}
