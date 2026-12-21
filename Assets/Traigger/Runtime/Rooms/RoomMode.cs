using System.Collections.Generic;
using UnityEngine;
namespace Traigger.Rooms {
    // Modo «Sala privada»: funcionalidad aparte dentro de la app. Reúne la sesión cifrada, la protección contra
    // capturas y la vista de los participantes. Mientras está activo, el estudio no debe emitir ni grabar (se avisa
    // con InRoom para que las salidas lo respeten).
    // Prototipo: cada participante se ve como una cabeza sencilla movida por su cara. Los avatares completos vendrán después.
    public class RoomMode : MonoBehaviour {
        public static bool InRoom{get;private set;}
        public RoomSession session; public RoomCaptureGuard guard; public FaceReceiver localFace;
        readonly Dictionary<uint,RoomPeerView> views=new Dictionary<uint,RoomPeerView>();
        Transform stage;
        void Awake(){
            if(!session)session=gameObject.AddComponent<RoomSession>();
            if(!guard)guard=gameObject.AddComponent<RoomCaptureGuard>();
            guard.session=session;
            session.OnAlert+=a=>Debug.LogWarning($"Traigger sala: {(a.id==session.MyId?"tú":Name(a.id))} — {a.what}");
            stage=new GameObject("Sala").transform;stage.SetParent(transform,false);
        }
        string Name(uint id)=>session.peers.TryGetValue(id,out var p)&&p.name!=""?p.name:"alguien";
        public void Create(){guard.Arm(true);session.CreateRoom();InRoom=true;}
        public bool Join(string invite){guard.Arm(true);InRoom=session.JoinRoom(invite);if(!InRoom)guard.Arm(false);return InRoom;}
        public void Leave(){session.Leave();guard.Arm(false);InRoom=false;foreach(var v in views.Values)if(v)Destroy(v.gameObject);views.Clear();}
        void Update(){
            if(!InRoom)return;
            if(!session.Active){Leave();return;}
            if(!localFace)localFace=FindAnyObjectByType<FaceReceiver>();
            if(localFace&&Time.unscaledTime-localFace.lastArrival<1)session.LocalFace=localFace.latest;
            // Vistas: una por participante, en semicírculo delante de la cámara.
            var stale=new List<uint>(views.Keys);int i=0,n=session.peers.Count;
            foreach(var p in session.peers.Values){
                stale.Remove(p.id);
                if(!views.TryGetValue(p.id,out var v)||!v){v=RoomPeerView.Create(stage,p.id);views[p.id]=v;}
                float a=n<=1?0:Mathf.Lerp(-35,35,i/(float)(n-1));i++;
                v.transform.localPosition=Quaternion.Euler(0,a,0)*new Vector3(0,1.5f,2.2f);
                v.transform.localRotation=Quaternion.Euler(0,180+a,0);
                v.Show(p.face,!guard.Hidden);
            }
            foreach(var id in stale){if(views[id])Destroy(views[id].gameObject);views.Remove(id);}
        }
        void OnDestroy(){if(InRoom)InRoom=false;}
    }
}
