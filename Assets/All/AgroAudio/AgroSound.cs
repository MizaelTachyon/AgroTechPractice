using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace AgroPack {
[DefaultExecutionOrder(180)]
public class AgroSound : MonoBehaviour {
 public AgroEffects fx;
 public AudioSource greenhouse,pumps,outside,snip,pour,valve,bubbles,dip,beep,mistA,mistB,printer,sanitizer;
 public Transform blade,handle,meter,sheet;
 public Shift attendant;
 public Bounds[] houses;
 public Bounds pumpRoom;
 public bool automatic=true;
 [Range(0,1)]public float ambience=.62f,actions=.82f;
 public bool mixing;
 Vector3 meterUp,paperIn;
 Quaternion opened,closed;
 float cut=10,turn=10,measure=10,printTime=10,nextCut=9,nextTurn=8,nextTest=13,nextPrint=16,time;
 bool sprayed;
 int cameraId=-1;
 void Awake(){
  opened=blade.rotation;closed=handle.rotation;meterUp=meter.position;paperIn=sheet.position;
 }
 readonly Bounds[] interiors={
  new Bounds(new Vector3(14,2,9),new Vector3(6.6f,4,8.6f)),
  new Bounds(new Vector3(19,2.7f,-9),new Vector3(10,5.4f,12)),
  new Bounds(new Vector3(13,1.5f,-29),new Vector3(4,3,5.3f)),
  new Bounds(new Vector3(-6.3f,1.5f,-37.4f),new Vector3(3.2f,3,3.8f))
 };
 float Zone(Bounds box,Vector3 p)=>Mathf.Clamp01(1-Mathf.Sqrt(box.SqrDistance(p))/1.15f);
 void Loop(AudioSource src,float level){
  if(!src||!src.isActiveAndEnabled)return;
  src.volume=Mathf.MoveTowards(src.volume,level,Time.deltaTime*(src.spatialBlend>0?2.8f:.48f));
  if(level>0&&!src.isPlaying)src.Play();
  if(level==0&&src.volume==0&&src.isPlaying)src.Stop();
 }
 void Hit(AudioSource src,float level){
  if(!src||!src.isActiveAndEnabled)return;
  src.volume=level*actions;src.Play();
 }
 void Spray(AudioSource src,int start,Vector3 p){
  float best=9999;Vector3 at=src.transform.position;
  for(int j=start;j<start+10;j++){
   var ps=fx.mist[j];if(!ps||!ps.gameObject.activeInHierarchy||!ps.emission.enabled||!ps.isPlaying)continue;
   float d=(ps.transform.position-p).sqrMagnitude;if(d<best){best=d;at=ps.transform.position;}
  }
  src.transform.position=at;
  Loop(src,best<36?.28f*actions:0);
 }
 public void Act(int id){
  switch(id){
   case 0:if(cut>.55f){cut=0;nextCut=time+14;}break;
   case 1:if(turn>.98f){turn=0;mixing=!mixing;Hit(valve,.82f);nextTurn=time+9;}break;
   case 2:if(measure>3){measure=0;nextTest=time+18;}break;
   case 3:if(printTime>3){printTime=0;Hit(printer,.66f);nextPrint=time+24;}break;
  }
 }
 public void Preview(int id){
  fx.Focus(-1);cameraId=id;
  if(id==1&&mixing)return;
  Act(id);
 }
 void Frame(){
  var cam=fx.views.view;
  Vector3 center,offset;
  switch(cameraId){
   case 0:center=blade.position;offset=new Vector3(.06f,.31f,-.16f);break;
   case 1:center=handle.position;offset=new Vector3(.32f,.21f,1.02f);break;
   case 2:center=meterUp+new Vector3(-.06f,-.086f,0);offset=new Vector3(-.26f,.26f,.55f);break;
   case 3:center=printer.transform.position;offset=new Vector3(-.72f,.42f,-.47f);break;
   default:return;
  }
  cam.orthographic=false;cam.fieldOfView=51;cam.nearClipPlane=.012f;
  cam.transform.position=center+offset;cam.transform.LookAt(center);
 }
 void LateUpdate(){
  float dt=Time.deltaTime;time+=dt;
#if ENABLE_INPUT_SYSTEM
  var k=Keyboard.current;
  if(k!=null){
   for(int i=0;i<10;i++)if(k[(Key)((int)Key.Digit0+i)].wasPressedThisFrame)cameraId=-1;
   if(k.zKey.wasPressedThisFrame)Preview(0);
   if(k.xKey.wasPressedThisFrame){fx.Focus(-1);cameraId=1;Act(1);}
   if(k.cKey.wasPressedThisFrame)Preview(2);
   if(k.vKey.wasPressedThisFrame)Preview(3);
  }
#endif
  if(automatic){
   if(time>=nextCut)Act(0);if(time>=nextTurn)Act(1);
   if(time>=nextTest)Act(2);if(time>=nextPrint)Act(3);
  }
  if(cut<.106f&&cut+dt>=.106f)Hit(snip,.82f);
  if(measure<.46f&&measure+dt>=.46f)Hit(dip,.62f);
  if(measure<1.66f&&measure+dt>=1.66f)Hit(beep,.28f);
  cut+=dt;turn+=dt;measure+=dt;printTime+=dt;
  float pinch=Mathf.SmoothStep(0,1,cut/.18f)-Mathf.SmoothStep(0,1,(cut-.23f)/.22f);
  blade.rotation=Quaternion.AngleAxis(9*pinch,Vector3.up)*opened;
  float q=Mathf.SmoothStep(0,1,turn/.68f);
  handle.rotation=Quaternion.AngleAxis(90*(mixing?q:1-q),Vector3.forward)*closed;
  meter.position=meterUp+Vector3.down*.088f*(Mathf.SmoothStep(0,1,measure/.74f)-Mathf.SmoothStep(0,1,(measure-2)/.71f));
  sheet.position=paperIn+Vector3.right*.092f+Vector3.left*.108f*(Mathf.SmoothStep(0,1,(printTime-.26f)/2.14f)-Mathf.SmoothStep(0,1,(printTime-2.67f)/.53f));
  bool pump=attendant.indicator.gameObject.activeInHierarchy;
  if(pump&&!sprayed)Hit(sanitizer,.73f);sprayed=pump;
  Frame();
  Vector3 p=fx.views.view.transform.position;
  float glass=Mathf.Max(Zone(houses[0],p),Zone(houses[1],p)),room=Zone(pumpRoom,p);
  Loop(greenhouse,.57f*ambience*glass);Loop(pumps,.52f*ambience*room);
  float walls=0;foreach(var box in interiors)walls=Mathf.Max(walls,Zone(box,p));
  Loop(outside,.43f*ambience*(1-Mathf.Max(glass,room))*(1-.88f*walls));
  Loop(pour,fx.stream.isPlaying&&fx.stream.emission.enabled?.54f*actions:0);
  Loop(bubbles,mixing&&turn>.55f?.43f*actions:0);
  Spray(mistA,0,p);Spray(mistB,10,p);
 }
 void OnDisable(){
  foreach(var a in GetComponentsInChildren<AudioSource>(true))a.Stop();
  if(blade)blade.rotation=opened;if(handle)handle.rotation=closed;
  if(meter)meter.position=meterUp;if(sheet)sheet.position=paperIn;
 }
}
}
