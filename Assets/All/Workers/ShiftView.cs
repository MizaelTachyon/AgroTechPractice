using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace AgroPack {
public class ShiftView:MonoBehaviour{
 public Shift[] workers;
 public Camera view;
 Vector3 home; Quaternion rotation; bool ortho; float field,near;
 int selected=-1;
 void Start(){
  home=view.transform.position;rotation=view.transform.rotation;ortho=view.orthographic;field=view.fieldOfView;near=view.nearClipPlane;
 }
 public void Select(int id){
  selected=id;
  if(id<0){
   view.orthographic=ortho;view.fieldOfView=field;view.nearClipPlane=near;
   view.transform.SetPositionAndRotation(home,rotation);
  }
 }
 void LateUpdate(){
#if ENABLE_INPUT_SYSTEM
 var keys=Keyboard.current;
 if(keys!=null){
 if(keys.digit0Key.wasPressedThisFrame)Select(-1);
 for(int i=0;i<workers.Length;i++)if(keys[(Key)((int)Key.Digit1+i)].wasPressedThisFrame)Select(i);
 }
#endif
 if(selected<0||selected>=workers.Length)return;
 Frame(workers[selected]);
 }
 public void Frame(Shift actor){
 var t=actor.transform;
 var center=t.position+Vector3.up+t.forward*.18f;
 Vector3 offset=new Vector3(1.9f,.55f,-.5f);
 switch(actor.motion.job){
 case AgroMotion.Job.HarvestWorker: offset=new Vector3(1.94f,.38f,.34f);break;
 case AgroMotion.Job.ForkliftDriver:offset=new Vector3(1.86f,.55f,.81f);break;
 case AgroMotion.Job.GeneralWorker:offset=new Vector3(1.93f,.52f,-.73f);break;
 case AgroMotion.Job.SanitaryWorker:offset=new Vector3(t.position.x>12.85f?-1.84f:1.84f,.52f,-.36f);break;
 case AgroMotion.Job.Agronomist:offset=new Vector3(-1.85f,.55f,.83f);break;
 }
 var staff=actor.GetComponent<StaffRoutine>();
 if(staff&&staff.current==StaffRoutine.Task.Driving){center=staff.seat+new Vector3(.21f,1.42f,0);offset=new Vector3(.12f,.18f,1.74f);}
 if(staff&&staff.current==StaffRoutine.Task.Microscope){center=t.position+new Vector3(.31f,1.19f,0);offset=new Vector3(-.36f,.42f,1.51f);}
 if(staff&&staff.current==StaffRoutine.Task.Phone){center=t.position+Vector3.up*1.41f;offset=t.right*1.14f+t.forward*.87f+Vector3.up*.23f;}
 if(staff&&staff.current==StaffRoutine.Task.Pruning){center=t.position+Vector3.up*1.24f+t.forward*.33f;offset=t.right*1.13f-t.forward*.42f+Vector3.up*.18f;}
 view.orthographic=false;view.fieldOfView=59;view.nearClipPlane=.025f;
 view.transform.position=center+offset;view.transform.LookAt(center);
 }
}
}


