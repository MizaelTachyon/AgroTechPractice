using UnityEngine;
namespace AgroPack {
public class StaffRoutine:MonoBehaviour{
 public enum Task {Normal,Typing,Microscope,Pruning,Driving,Phone,Pouring}
 public Task task;
 public Transform phone,shears,blade,jug,nozzle;
 public AgroEffects fx;
 public AudioSource snip;
 public Vector3 seat;
 public bool seated;
 public bool useStation;
 public float age;
 public bool mixer;
 public Task current;
 Quaternion bladeOpen,jugRest;
 Vector3 spout,body;
 bool cutting;
 
 public void Init(){
  if(blade)bladeOpen=blade.localRotation;
  if(jug){jugRest=jug.rotation;spout=nozzle.position;body=jug.position;}
 }
 public void Pose(AgroMotion actor,float t,float dt){
  var j=actor.joints;
  Task requested=mixer?Task.Pouring:task;
  if(requested!=current){age=0;current=requested;}
  age+=dt;

  if(phone)phone.gameObject.SetActive(current==Task.Phone);
  if(shears)shears.gameObject.SetActive(current==Task.Pruning);
  if(current==Task.Normal)return;
  actor.ResetPose();
  var root=transform;
  Vector3 P(float x,float y,float z)=>root.TransformPoint(x,y,z);
  float wave=Mathf.Sin(t*2.7f),cycle=actor.pulse;
  var lf=j[8].position;var rf=j[14].position;
  float lean=0,bend=0,look=0,yaw=0;
  Vector3 hip=j[0].position;
  Vector3 left=P(-.25f,1,.04f),right=P(.25f,1,.04f);
  if(actor.tool && actor.tool.gameObject.activeSelf)actor.tool.gameObject.SetActive(false);
  switch(current){
   case Task.Typing:
    lean=28+1.8f*wave;bend=.066f;look=-11;
    left=P(-.103f+.026f*wave,.89f+.017f*Mathf.Sin(21*t),.403f+.028f*Mathf.Sin(6*t));
    right=P(.105f+.03f*Mathf.Sin(3*t),.89f+.017f*Mathf.Cos(24*t),.42f+.04f*Mathf.Cos(5*t));
    break;
   case Task.Microscope:
    lean=36+1.5f*wave;bend=.15f;look=6;
    left=P(-.11f,1.04f,.46f);right=P(.14f,1.01f+.02f*wave,.455f);
    break;
   case Task.Pruning:
    lean=14+6*cycle;look=3;
    left=P(-.15f,1.18f+.036f*wave,.46f);
    right=P(.155f,1.208f+.04f*wave,.28f+.175f*cycle);
    if(shears){
     shears.SetPositionAndRotation(right+root.forward*.135f+root.up*.028f,root.rotation*Quaternion.Euler(-104,0,0));
     blade.localRotation=bladeOpen*Quaternion.AngleAxis(10*Mathf.SmoothStep(0,1,(cycle-.73f)/.22f),Vector3.forward);
     if(!cutting&&cycle>.83f){if(snip)snip.Play();cutting=true;}
     if(cycle<.4f)cutting=false;
    }
    break;
   case Task.Phone:
    yaw=8*Mathf.Sin(3*t);look=3*wave;
    right=P(.148f,1.53f,.04f);left=P(-.24f,1.13f+.13f*wave,.31f+.065f*Mathf.Cos(t*3));
    break;
   case Task.Driving:
    var origin=useStation?seat:root.position;
    float mount=useStation?Mathf.SmoothStep(0,1,Mathf.Min(age/1.05f,remaining/1.05f)):1;
    seated=mount>.8f;
    hip=Vector3.Lerp(hip,origin+root.up*1.17f,mount)+root.up*(.23f*Mathf.Sin(Mathf.PI*mount));
    lean=11*mount;look=-6*mount;yaw=7*wave;
    for(int s=-1;s<=1;s+=2){
     var grip=origin+root.TransformVector(s*.147f,1.23f+s*.017f*wave,.448f+s*.045f*wave);
     if(s<0)left=Vector3.Lerp(left,grip,mount);else right=Vector3.Lerp(right,grip,mount);
     var leg=origin+root.TransformVector(s*.144f,.69f,.466f);
     var lift=root.up*(.33f*Mathf.Sin(mount*Mathf.PI));
     if(s<0)lf=Vector3.Lerp(lf,leg,mount)+lift;else rf=Vector3.Lerp(rf,leg,mount)+lift;
    }
    break;
   case Task.Pouring:
    float phase=fx?fx.Phase:t%8;
    float amount=Mathf.SmoothStep(0,1,Mathf.Min((phase-5)/.98f,(8-phase)/1.1f));
    float angle=25+amount*80;
    lean=6+3*wave;look=4;
    if(jug){
     var q=Quaternion.AngleAxis(angle,Vector3.forward);
     jug.rotation=q*jugRest;jug.position=spout+q*(body-spout);
     nozzle.SetPositionAndRotation(spout,Quaternion.identity);
     var mid=spout+q*new Vector3(-.085f,.19f,.095f);
     left=mid+new Vector3(-.08f,.036f,.203f);right=mid+new Vector3(-.054f,-.064f,-.248f);
    }else{
     left=P(-.18f,1.46f-.235f*amount,.36f);right=P(.183f,1.31f-.20f*amount,.39f);
    }
    break;
  }
  j[0].position=hip-root.up*bend;
  j[1].rotation=Quaternion.AngleAxis(lean,root.right)*j[1].rotation;
  j[2].rotation=Quaternion.AngleAxis(yaw,root.up)*Quaternion.AngleAxis(look,root.right)*j[2].rotation;
  if(current==Task.Phone){
   right=j[2].position+root.TransformVector(.14f,-.055f,.025f);
   if(phone)phone.SetPositionAndRotation(right+root.TransformVector(-.033f,.078f,0),root.rotation*Quaternion.Euler(-9,0,0));
  }
  for(int s=-1;s<=1;s+=2){
   int i=s<0?3:9;
   var rest=j[i+5].rotation;
   actor.Solve(i+3,s<0?lf:rf,root.forward);
   j[i+5].rotation=rest;
   actor.Solve(i,s<0?left:right,root.TransformDirection(current==Task.Phone&&s>0?1:s*.67f,-1,current==Task.Phone&&s>0?.6f:-.35f));
  }
 }
 public float remaining=20;
}
}
