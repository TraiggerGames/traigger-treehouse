using System;
using System.Collections.Generic;
using UnityEngine;
namespace Traigger.Rooms {
    // Enlace entre la pestaña «Sala» de la interfaz nativa (TraiggerRoomTab.swift) y el modo sala.
    [Serializable]public class RoomPeerState{public string id,name;public bool guarded,live;}
    [Serializable]public class RoomState{
        public bool active,host,blocks,hidden;public string status,invite,reply,name;
        public RoomPeerState[] peers=new RoomPeerState[0];public string[] alerts=new string[0];
    }
    public static class RoomBridge {
        static readonly List<string> alerts=new List<string>();
        static RoomMode Mode(MonoBehaviour owner,bool create){
            var m=owner.GetComponent<RoomMode>();
            if(!m&&create){m=owner.gameObject.AddComponent<RoomMode>();
                m.session.displayName=PlayerPrefs.GetString("traigger.room.name","Invitado");
                m.session.OnAlert+=a=>{alerts.Add($"{DateTime.Now:HH:mm} · {(a.id==m.session.MyId?"Tú":PeerName(m,a.id))}: {a.what}");if(alerts.Count>8)alerts.RemoveAt(0);};}
            return m;
        }
        static string PeerName(RoomMode m,uint id)=>m.session.peers.TryGetValue(id,out var p)&&p.name!=""?p.name:"Alguien";
        public static void Command(MonoBehaviour owner,string cmd,string s){
            var m=Mode(owner,true);s=s??"";
            switch(cmd){
                case "room.name":s=s.Trim();if(s.Length>32)s=s.Substring(0,32);if(s!=""){m.session.displayName=s;PlayerPrefs.SetString("traigger.room.name",s);}break;
                case "room.create":alerts.Clear();m.Create();break;
                case "room.join":alerts.Clear();m.Join(s);break;
                case "room.reply":m.session.AcceptReply(s);break;
                case "room.kick":if(uint.TryParse(s,out var id))m.session.Kick(id);break;
                case "room.leave":m.Leave();break;
            }
        }
        public static RoomState State(MonoBehaviour owner){
            var m=Mode(owner,false);var st=new RoomState{status="Fuera de la sala",name=PlayerPrefs.GetString("traigger.room.name","")};
            if(!m)return st;var s=m.session;
            st.active=RoomMode.InRoom&&s.Active;st.host=s.IsHost;st.status=s.Status;st.invite=s.Invite;st.reply=s.Reply;
            st.blocks=m.guard.Blocks;st.hidden=m.guard.Hidden;st.alerts=alerts.ToArray();
            var list=new List<RoomPeerState>();float now=Time.unscaledTime;
            foreach(var p in s.peers.Values)list.Add(new RoomPeerState{id=p.id.ToString(),name=p.name,guarded=p.guarded,live=p.face!=null&&now-p.lastSeen<2});
            st.peers=list.ToArray();return st;
        }
    }
}
