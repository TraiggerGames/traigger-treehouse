using System;
using System.Linq;
using System.Text;
using System.Net;
using System.Net.Sockets;
using UnityEditor;
using UnityEngine;

namespace Traigger.Editor {
    public static class SharedMotionCheck {
        [MenuItem("Traigger/Pruebas/Movimiento compartido y OSC")]
        public static void Check(){
            // Solo se prueba en el propio ordenador, sin enviar nada a otro equipo.
            var p=new StudioController.MotionPacket{version=1,joints=new float[58],face=new FaceFrame{jawOpen=.75f}};
            p.joints[11]=-.65f;p.joints[19]=1;
            var bytes=Encoding.UTF8.GetBytes(JsonUtility.ToJson(p));
            using(var rx=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))
            using(var tx=new UdpClient()){
                rx.Client.ReceiveTimeout=1000;
                tx.Send(bytes,bytes.Length,(IPEndPoint)rx.Client.LocalEndPoint);
                IPEndPoint endpoint=null;
                var copy=JsonUtility.FromJson<StudioController.MotionPacket>(Encoding.UTF8.GetString(rx.Receive(ref endpoint)));
                if(!StudioController.ValidMotion(copy)||copy.joints[11]!=-.65f||copy.face.jawOpen!=.75f)throw new Exception("UDP");
            }
            // Probar el mismo puente que emplea la webcam, incluida la desaparición de las piernas.
            var test=new GameObject("Prueba temporal de captura"){hideFlags=HideFlags.HideAndDontSave};
            try{
                var studio=test.AddComponent<StudioController>();
                var tick=typeof(StudioController).GetMethod("UpdateMotion",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                object[] input={null};
                studio.ApplyBridgeCommand(new StudioController.BridgeCommand{cmd="motion.camera",s=Encoding.UTF8.GetString(bytes)});
                tick.Invoke(studio,input);
                if(!studio.motionLive||studio.motion[19]!=1||((FaceFrame)input[0]).jawOpen!=.75f)throw new Exception("Puente de cámara");
                studio.ApplyBridgeCommand(new StudioController.BridgeCommand{cmd="motion.camera",s="{\"version\":1,\"face\":{\"jawOpen\":0.2}}"});
                input[0]=null;tick.Invoke(studio,input);
                if(studio.motionLive||((FaceFrame)input[0]).jawOpen!=.2f)throw new Exception("Pose retenida sin cuerpo");
                studio.tracking=false;tick.Invoke(studio,input);
                if(studio.motionLive)throw new Exception("Seguimiento apagado");
            }finally{UnityEngine.Object.DestroyImmediate(test);}
            p.joints[19]=float.NaN;
            if(StudioController.ValidMotion(p)||StudioController.LocalAddress("8.8.8.8",out _))throw new Exception("Validación");
            var osc=StudioController.OscFloat("Jaw",.5f);
            if(osc.Length%4!=0||!osc.Skip(osc.Length-8).SequenceEqual(new byte[]{44,102,0,0,63,0,0,0}))throw new Exception("OSC");
            Debug.Log("TRAIGGER_MOTION_PASS");
        }
    }
}
