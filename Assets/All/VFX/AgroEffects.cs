using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace AgroPack {
[DefaultExecutionOrder(120)]
public class AgroEffects:MonoBehaviour{
 public ShiftView views;
 public ParticleSystem[] mist,drips,dust;
 public ParticleSystem stream,splash;
 public Transform lid; public Quaternion closed;
 public bool dosing=true,fogging=true,irrigation=true,pollen=true;
 int selected=-1;
 public float Phase=>clock%8; float clock; ParticleSystem[] shafts; void Awake(){shafts=System.Array.ConvertAll(dust,p=>p.transform.parent.Find("Sunlight").GetComponent<ParticleSystem>());}
 void Set(ParticleSystem p,bool on){
  if(!p)return;
  var m=p.emission;if(m.enabled!=on)m.enabled=on;
 }
 void OnDisable(){
  foreach(var group in new[]{mist,drips,dust})if(group!=null)foreach(var p in group)Set(p,false);if(shafts!=null)foreach(var p in shafts)Set(p,false);Set(stream,false);Set(splash,false);
  if(selected>=0 && views)views.Select(-1);selected=-1;
 }
 void Update(){
  clock+=Time.deltaTime;
  bool flow=dosing&&lid&&Quaternion.Angle(lid.localRotation,closed)>70&&clock%8<5;
  Set(stream,flow);Set(splash,dosing&&clock>.19f&&(clock-.19f)%8<5&&lid&&Quaternion.Angle(lid.localRotation,closed)>70);
  for(int i=0;i<mist.Length;i++){
   bool spray=fogging&&(clock+i%5*.25f)%12<6;
   Set(mist[i],spray);Set(drips[i],irrigation&&!spray);
  }
  foreach(var p in dust)Set(p,pollen);foreach(var p in shafts)Set(p,pollen);
 }
 public void Focus(int id){
  selected=id;views.Select(-1);
  if(id==0||id==1)clock=1;
  if(id==2){clock=7;if(irrigation)drips[0].Emit(1);}
 }
 void LateUpdate(){
#if ENABLE_INPUT_SYSTEM
 var k=Keyboard.current;
 if(k!=null){
  for(int i=0;i<6;i++)if(k[(Key)((int)Key.Digit0+i)].wasPressedThisFrame)selected=-1;
  for(int i=0;i<4;i++)if(k[(Key)((int)Key.Digit6+i)].wasPressedThisFrame)Focus(i);
 }
#endif
 if(selected>=0)Frame(selected);
 }
 public void Frame(int id){
  var c=views.view;c.orthographic=false;c.nearClipPlane=.018f;c.fieldOfView=51;
  Vector3 target,offset;
  if(id==0){target=stream.transform.position+new Vector3(-.29f,-.21f,0);offset=new Vector3(.65f,.34f,-1.64f);}
  else if(id==1){target=mist[12].transform.position+Vector3.down*.65f;offset=new Vector3(2,.1f,2.4f);}
  else if(id==2){target=drips[0].transform.position+Vector3.down*.27f;offset=new Vector3(.36f,-.1f,.76f);}
  else {target=dust[0].transform.position;offset=new Vector3(2.4f,.12f,0);}
  c.transform.position=target+offset;c.transform.LookAt(target);
 }
}
}



