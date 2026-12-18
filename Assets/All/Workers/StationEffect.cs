using UnityEngine;
namespace AgroPack {
[DefaultExecutionOrder(80)]
public class StationEffect:MonoBehaviour{
 public Shift worker;
 public Transform part;
 public Transform product;
 public Vector3 travel;
 Vector3 initial;
 float progress;
 bool holding;
 void Start(){initial=part.position;}
 void LateUpdate(){
  bool active=worker.motion.mode==AgroMotion.Mode.Work&&worker.equipment&&worker.equipment.gameObject.activeInHierarchy;
  float pulse=worker.motion.pulse;
  float amount=active?pulse:0;
  if(worker.motion.job==AgroMotion.Job.GeneralWorker)amount=active?1-pulse:0;
  progress=Mathf.MoveTowards(progress,amount,Time.deltaTime*1.6f);
  part.position=initial+travel*progress;
  if(product){
    if(!active||pulse<.06f)holding=false;
    else if(pulse>.96f)holding=true;
    product.position=holding?worker.motion.joints[11].position:worker.contact.position;
    product.gameObject.SetActive(!holding||active);
  }
 }
}
}
