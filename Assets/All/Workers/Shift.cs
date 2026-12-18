using UnityEngine;
namespace AgroPack {
[DefaultExecutionOrder(-50)]
public class Shift:MonoBehaviour {
 public AgroMotion motion;
 public Transform equipment;
 public Transform[] path;
 public Transform indicator;
 public Transform contact;
 public float pace=.72f;
 public float duration=5;
 [System.NonSerialized] public int visits;
 int next,dir=1;
 float wait;

 StaffRoutine staff;
 void Start(){staff=GetComponent<StaffRoutine>();

  Begin();
 }
 void Begin(){
  visits++;wait=duration;motion.mode=AgroMotion.Mode.Work;
 }
 bool Face(Vector3 aim){
  aim.y=0;if(aim.sqrMagnitude<.00001f)return true;
  var q=Quaternion.LookRotation(aim);
  transform.rotation=Quaternion.RotateTowards(transform.rotation,q,Time.deltaTime*180);
  return Quaternion.Angle(q,transform.rotation)<2;
 }
 void Update(){
  if(!equipment||path.Length<2)return;
  if(staff)staff.task=StaffRoutine.Task.Normal;
  if(wait>0){
   wait-=Time.deltaTime;
   bool work=next==0;
   if(staff){
    staff.remaining=wait;
    if(work){
     if(motion.job==AgroMotion.Job.Agronomist&&wait<duration-2)staff.task=StaffRoutine.Task.Typing;
     if(motion.job==AgroMotion.Job.HarvestWorker&&wait<duration-2.6f)staff.task=StaffRoutine.Task.Pruning;
     if(motion.job==AgroMotion.Job.ForkliftDriver)staff.task=StaffRoutine.Task.Driving;
    }else{
     if(motion.job==AgroMotion.Job.Agronomist)staff.task=StaffRoutine.Task.Microscope;
     if(motion.job==AgroMotion.Job.GeneralWorker)staff.task=StaffRoutine.Task.Phone;
    }
   }
   if(indicator)indicator.gameObject.SetActive(work&&wait>.28f&&wait<duration-.3f);


   if(wait<=0){

    dir=next==0?1:-1;next+=dir;motion.mode=AgroMotion.Mode.Idle;
   }
   return;
  }
  Vector3 delta=path[next].position-transform.position;
  if(delta.sqrMagnitude>.00001f){
   if(!Face(delta)){motion.mode=AgroMotion.Mode.Idle;return;}
   motion.mode=AgroMotion.Mode.Walk;
   transform.position=Vector3.MoveTowards(transform.position,path[next].position,pace*Time.deltaTime);
   return;
  }
  motion.mode=AgroMotion.Mode.Idle;
  if(next==0||next==path.Length-1){
   if(!Face(path[next].forward))return;
   if(next==0)Begin();else wait=staff&&(motion.job==AgroMotion.Job.Agronomist||motion.job==AgroMotion.Job.GeneralWorker)?6:1.8f;
  }else next+=dir;
 }
 void OnDrawGizmosSelected(){
  Gizmos.color=Color.cyan;
  for(int i=1;i<path.Length;i++)if(path[i-1]&&path[i])Gizmos.DrawLine(path[i-1].position,path[i].position);
 }
}
}



