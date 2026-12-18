using UnityEngine;
namespace AgroPack {
public class AgroMotion:MonoBehaviour {
 public enum Mode {Idle,Walk,Work,Demo}
 public enum Job {Agronomist,HarvestWorker,ForkliftDriver,GeneralWorker,SanitaryWorker}
 public Mode mode;
 public Job job;
 public Transform[] joints;
 public Transform tool;
 public float speed=1;
 Quaternion[] rest;
 Vector3 hips;
 float clock,walk,work;
 Animator rig; Shift station; [System.NonSerialized] public float pulse;
 StaffRoutine staff;
 public void Awake(){staff=GetComponent<StaffRoutine>();if(staff)staff.Init();
  rig=GetComponentInChildren<Animator>();station=GetComponent<Shift>();
  rest=System.Array.ConvertAll(joints,b=>b.localRotation);
  hips=joints[0].localPosition;
 }
 public void ResetPose(){
  for(int i=0;i<joints.Length;i++)joints[i].localRotation=rest[i];
  joints[0].localPosition=hips;
 }
 void OnDisable(){if(rest!=null && (!rig||!rig.runtimeAnimatorController))ResetPose();if(tool)tool.gameObject.SetActive(false);}
 public void Solve(int i,Vector3 target,Vector3 pole){
  var a=joints[i];var b=joints[i+1];var c=joints[i+2];
  float l=(b.position-a.position).magnitude,r=(c.position-b.position).magnitude;
  var v=target-a.position;float d=Mathf.Clamp(v.magnitude,Mathf.Abs(l-r)+.0001f,l+r-.00001f);
  float x=(l*l-r*r+d*d)/(2*d);
  var bend=Vector3.ProjectOnPlane(pole,v).normalized;
  var mid=v.normalized*x+bend*Mathf.Sqrt(Mathf.Max(0,l*l-x*x));
  a.rotation=Quaternion.FromToRotation(b.position-a.position,mid)*a.rotation;
  b.rotation=Quaternion.FromToRotation(c.position-b.position,target-b.position)*b.rotation;
 }
 [System.NonSerialized] public bool manual; void LateUpdate(){if(!manual)Step(Time.deltaTime);} public void Step(float seconds){
  if(rig && rig.runtimeAnimatorController){enabled=false;return;}
  clock+=seconds*speed;
  float t=clock,cycle=t%12;
  Mode m=mode==Mode.Demo?(cycle<2?Mode.Idle:cycle<6?Mode.Walk:Mode.Work):mode;
  float dt=seconds*4;
  walk=Mathf.MoveTowards(walk,m==Mode.Walk?1:0,dt);
  work=Mathf.MoveTowards(work,m==Mode.Work?1:0,dt);
  ResetPose();
  var root=transform;
  float a=t*Mathf.PI*1.65f;
  if(m==Mode.Idle)joints[0].position+=root.right*(.028f*Mathf.Sin(.84f*t));
  pulse=.5f-.5f*Mathf.Cos(t*2.7f);
  float lean=station && job==Job.Agronomist?6+24*pulse:station && job==Job.ForkliftDriver?17:job==Job.HarvestWorker?9+14*pulse:job==Job.GeneralWorker?12*pulse:4;
  float crouch=job==Job.GeneralWorker?.045f*pulse:job==Job.HarvestWorker?.085f*pulse:0;
  Vector3 lf=joints[8].position,rf=joints[14].position;
  joints[0].position+=root.TransformVector( .022f*walk*Mathf.Sin(a),-walk*(.019f+.014f*Mathf.Cos(2*a))-work*crouch,0);
  joints[1].rotation=root.rotation*Quaternion.Euler(lean*work+Mathf.Sin(t*1.7f),-6*walk*Mathf.Cos(a),0)*Quaternion.Inverse(root.rotation)*joints[1].rotation;
  joints[2].rotation=root.rotation*Quaternion.Euler(10*work,6*Mathf.Sin(t+transform.position.x)*(1-walk),0)*Quaternion.Inverse(root.rotation)*joints[2].rotation;
  float turn=20*Mathf.Sin(t*2);
  Vector3 center=new Vector3(0,1.14f,.38f);
  if(job==Job.GeneralWorker)center=new Vector3(0,1.10f-.30f*pulse,.34f);
  if(job==Job.ForkliftDriver)center=new Vector3(0,1.23f,.47f);
  if(job==Job.SanitaryWorker)center=new Vector3(.16f+.15f*Mathf.Sin(t*2),1.18f,.46f);
  if(job==Job.HarvestWorker)center=new Vector3(-.14f,.95f,.38f);
  var rot=Quaternion.Euler(job==Job.Agronomist?45:0,0,job==Job.ForkliftDriver?turn:0);
  if(tool){tool.gameObject.SetActive(work>.85f && (!station || job==Job.HarvestWorker || job==Job.Agronomist));tool.localPosition=center;tool.localRotation=rot;}
  for(int s=-1;s<=1;s+=2){
   int i=s<0?3:9;
   var foot=joints[i+5];var q=foot.rotation;
   float lift=Mathf.Max(0,s*Mathf.Sin(a));
   var goal=(s<0?lf:rf)+root.TransformVector(0,walk*.105f*lift*lift,-walk*.21f*s*Mathf.Cos(a));
   Solve(i+3,goal,root.forward);foot.rotation=q;
   Vector3 shoulder=root.InverseTransformPoint(joints[i].position);
   float len=(Vector3.Distance(joints[i].position,joints[i+1].position)+Vector3.Distance(joints[i+1].position,joints[i+2].position))/root.lossyScale.y;
   var hand=shoulder+new Vector3(.095f*s,-len*.965f,.06f+.19f*s*walk*Mathf.Cos(a)+.012f*Mathf.Sin(t*2+s));
   Vector3 action=center;
   switch(job){
    case Job.Agronomist: action+=rot*new Vector3(s<0?-.16f:.07f,s<0?0:.09f*Mathf.Sin(t*4),s<0?0:-.13f);break;
    case Job.ForkliftDriver:action+=rot*Vector3.right*.18f*s;break;
    case Job.HarvestWorker:action+=s<0?new Vector3(-.13f,0,0):Vector3.Lerp(new Vector3(.06f,.12f,0),new Vector3(.43f,.27f,.32f),pulse);break;
    case Job.GeneralWorker:action.x=.265f*s;action.z-=.075f;action.y+=.04f;break;
    case Job.SanitaryWorker:action+=s>0?Vector3.zero:new Vector3(-.1f,-.10f,.015f);break;
   }
   if(station && station.contact){
    Vector3 touch=root.InverseTransformPoint(station.contact.position);
    switch(job){
     case Job.Agronomist: if(s>0)action=Vector3.Lerp(action,touch,pulse);break;
     case Job.HarvestWorker: if(s>0)action=Vector3.Lerp(center+new Vector3(.04f,.16f,0),touch,pulse);break;
     case Job.SanitaryWorker: action=touch+new Vector3(s*.056f,s>0?.018f*pulse:-.015f,-.04f);break;
     case Job.ForkliftDriver:action=touch+new Vector3(s*.05f,.025f*pulse,-.045f);break;
     case Job.GeneralWorker:action=touch+new Vector3(s*.305f,.03f,-.07f);break;
    }
   }

   Solve(i,root.TransformPoint(Vector3.Lerp(hand,action,work)),root.TransformDirection(.55f*s,-1,-.7f));
  }
  if(staff)staff.Pose(this,t,seconds);
 }
}
}
