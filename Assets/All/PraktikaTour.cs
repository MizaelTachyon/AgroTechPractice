using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Animations;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace AgroPack {
public class PraktikaTour : MonoBehaviour {
 [System.Serializable] public class Stop {
  public string number,title;
  public GameObject group;
  public Vector3 center,size;
  public AnimationClip animation;
  public AudioClip sound;
  public Transform prop;
  public Quaternion footL,footR;
 }
 public Stop[] stops;
 public Camera view;
 public AudioSource speaker;
 public int index;
 public bool autoplay;
 readonly string[] sections={"2.1","2.2","2.3","2.4","2.5","3.1","3.2","4.1","4.2","5."};
 readonly string[] names={"Здания","Растения","Приборы","Логистика","Мебель","Люди","Движения","Фон","Звуки","Эффекты"};
 float yaw,pitch,zoom,age;
 PlayableGraph graph;
 void Start(){Go(0);}
 void OnDestroy(){if(graph.IsValid())graph.Destroy();}
 public void Go(int i){
  if(graph.IsValid())graph.Destroy();
  speaker.Stop();index=(i+stops.Length)%stops.Length;
  for(int j=0;j<stops.Length;j++)stops[j].group.SetActive(j==index);
  var s=stops[index];age=0;zoom=1;yaw=201;pitch=s.size.y<s.size.z*.52f?32:16;
  if(s.number.StartsWith("3.")){pitch=9;zoom=.88f;}
  if(s.number.StartsWith("3.2"))yaw=232;
  if(s.number=="3.2.7")yaw=259;
  if(s.number=="3.2.5"){yaw=209;foreach(var t in s.prop.GetComponentsInChildren<Transform>())if(t.name.StartsWith("PIVOT_Cap"))t.gameObject.SetActive(false);}
  if(s.number=="3.2.3"){yaw=250;pitch=21;}
  if(s.number=="3.2.8")yaw=214;
  if(s.number=="3.2.6"||s.number=="3.2.4")yaw=253;
  if(s.number=="2.3.5"||s.number=="4.2.5"||s.number=="4.2.6"){yaw=206;pitch=52;}
  if(s.number=="5.3"){var ps=s.group.GetComponentInChildren<ParticleSystem>();var emission=ps.emission;emission.rateOverTime=6;var main=ps.main;main.startLifetime=.35f;main.startSizeX=.023f;main.startSizeY=.043f;main.startSizeZ=.023f;}
  if(s.sound){speaker.clip=s.sound;speaker.loop=s.sound.name.StartsWith("AMB")||s.sound.name.EndsWith("_Loop");speaker.Play();}
  if(s.animation){
   var a=s.group.GetComponentInChildren<Animator>();
   a.applyRootMotion=false;a.cullingMode=AnimatorCullingMode.AlwaysAnimate;
   graph=PlayableGraph.Create("Tour");var output=AnimationPlayableOutput.Create(graph,"Pose",a);
   output.SetSourcePlayable(AnimationClipPlayable.Create(graph,s.animation));graph.Play();
  }
  Frame();
 }
 void LateUpdate(){
  var s=stops[index];if(!s.animation)return;
  var m=s.group.GetComponentInChildren<AgroMotion>();var r=m.GetComponent<StaffRoutine>();var j=m.joints;var root=m.transform;
  if(s.number=="3.2.7"){
   j[0].position=root.position+Vector3.up*1.17f;
   for(int a=-1;a<=1;a+=2){m.Solve(a<0?6:12,root.TransformPoint(.14f*a,.69f,.466f),root.forward);
   m.Solve(a<0?3:9,root.TransformPoint(.147f*a,1.23f,.448f),root.right*a-Vector3.up);}
  }
  j[8].rotation=s.footL;j[14].rotation=s.footR;
  if(s.number=="3.2.3"&&r.shears){r.shears.gameObject.SetActive(true);r.shears.SetPositionAndRotation(j[11].position+root.forward*.093f,Quaternion.Euler(-104,0,0));}
  if(s.number=="3.2.8"&&r.phone){r.phone.gameObject.SetActive(true);r.phone.SetPositionAndRotation(j[11].position+new Vector3(-.03f,.06f,0),Quaternion.Euler(-9,0,0));}
  if(s.prop){s.prop.SetPositionAndRotation((j[5].position+j[11].position)*.5f,Quaternion.Euler(0,0,85-38*Mathf.Cos(age*.7854f)));}
 }
 void Frame(){
  var s=stops[index];var t=view.transform;t.rotation=Quaternion.Euler(pitch,yaw,0);
  float span=0;for(int j=0;j<8;j++){
    var v=Quaternion.Inverse(t.rotation)*Vector3.Scale(s.size,new Vector3((j&1)-.5f,((j>>1)&1)-.5f,((j>>2)&1)-.5f));
    span=Mathf.Max(span,Mathf.Abs(v.y)/.67f,Mathf.Abs(v.x)/(.87f*view.aspect));
  }
  view.orthographicSize=span*zoom;
  float d=s.size.magnitude;t.position=s.center-t.forward*(d*2+1);
  view.farClipPlane=d*5+5;
 }
 void Update(){
  age+=Time.deltaTime;
#if ENABLE_INPUT_SYSTEM
  var k=Keyboard.current;
  if(k!=null){
   if(k.rightArrowKey.wasPressedThisFrame)Go(index+1);
   if(k.leftArrowKey.wasPressedThisFrame)Go(index-1);
   if(k.spaceKey.wasPressedThisFrame)autoplay=!autoplay;
   if(k.homeKey.wasPressedThisFrame)Go(0);
  }
  var m=Mouse.current;if(m!=null){
   if(m.rightButton.isPressed){yaw+=m.delta.ReadValue().x*.35f;pitch=Mathf.Clamp(pitch-m.delta.ReadValue().y*.3f,-8,82);}
   zoom=Mathf.Clamp(zoom*Mathf.Exp(-m.scroll.ReadValue().y*.001f),.2f,2);
  }
#endif
  if(autoplay&&age>Mathf.Max(6,stops[index].animation?stops[index].animation.length+.4f:0))Go(index+1);
  Frame();
 }
 GUIStyle label,button;
 void OnGUI(){
  if(label==null){
   label=new GUIStyle(GUI.skin.label){fontSize=24,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft};
   button=new GUIStyle(GUI.skin.button){fontSize=16};
  }
  float scale=Mathf.Min(Screen.width/1120f,Screen.height/600f),w=Screen.width/scale,h=Screen.height/scale;
  GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
  var s=stops[index];Color navy=new Color(.035f,.11f,.15f),mint=new Color(.47f,.96f,.78f);
  void Bar(Rect r,Color c){GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=Color.white;}
  Bar(new Rect(0,0,w,70),navy);Bar(new Rect(0,h-101,w,101),navy);
  Bar(new Rect(0,67,w*(index+1)/stops.Length,3),mint);
  GUI.color=mint;GUI.Label(new Rect(24,7,210,52),"PRAKTIKA",label);GUI.color=Color.white;
  GUI.Label(new Rect(205,7,w-350,52),s.number+"    "+s.title,label);
  GUI.Label(new Rect(w-122,7,120,52),(index+1).ToString("00")+" / "+stops.Length,label);
  float x=w*.5f-540;
  for(int j=0;j<sections.Length;j++){
   var key=sections[j];GUI.color=s.number.StartsWith(key)?mint:Color.white;
   if(GUI.Button(new Rect(x+108*j,h-94,105,36),names[j],button))Go(System.Array.FindIndex(stops,v=>v.number.StartsWith(key)));
  }
  GUI.color=Color.white;
  if(GUI.Button(new Rect(x,h-50,114,38),"‹  Назад",button))Go(index-1);
  if(GUI.Button(new Rect(x+119,h-50,114,38),"Далее  ›",button))Go(index+1);
  if(GUI.Button(new Rect(x+238,h-50,132,38),autoplay?"Пауза":"Автопоказ",button)){autoplay=!autoplay;age=0;}
  if(GUI.Button(new Rect(x+375,h-50,138,38),s.sound?"Звук заново":"Сначала",button))Go(index);
  GUI.Label(new Rect(x+534,h-46,550,36),"← →   листать       ПКМ   вращать       Колесо   масштаб       Пробел   автопоказ");
 }
}
}
