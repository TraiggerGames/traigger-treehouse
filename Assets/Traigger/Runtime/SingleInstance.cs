#if (UNITY_STANDALONE_OSX||UNITY_STANDALONE_WIN||UNITY_STANDALONE_LINUX)&&!UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using UnityEngine;
namespace Traigger {
    // Un solo Treehouse a la vez: dos se pelean por la cámara, los puertos y la cámara virtual, y la captura falla.
    // La primera instancia reserva un puerto local; la siguiente la trae al frente y se cierra antes de abrir la cámara.
    // En iPhone, iPad, Vision Pro y Android ya lo garantiza el sistema.
    static class SingleInstance {
        const int Port=49987;
        const string Hello="TRAIGGER-TREEHOUSE ";
        static TcpListener listener;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        static void Check(){
            // Dos intentos: la anterior puede estar terminando de cerrarse.
            for(int attempt=0;attempt<2;attempt++){
                if(Reserve())return;
                int other=Ask();
                if(other>0){
                    UnityEngine.Debug.Log("Traigger: ya hay otro Treehouse abierto ("+other+"); se cierra este");
                    RaiseWindow(other);
                    Process.GetCurrentProcess().Kill();   // sin esperar al final del fotograma: la escena abriría la cámara
                    return;
                }
                Thread.Sleep(300);
            }
            UnityEngine.Debug.LogWarning("Traigger: el puerto "+Port+" lo usa otro programa; no se comprueba si hay dos Treehouse");
        }

        static bool Reserve(){
            try{
                var l=new TcpListener(IPAddress.Loopback,Port);l.Server.ExclusiveAddressUse=true;l.Start();listener=l;
            }catch(SocketException){return false;}
            string reply=Hello+Process.GetCurrentProcess().Id+"\n",data=Application.dataPath;
            new Thread(()=>Serve(reply,data)){IsBackground=true,Name="Traigger instancia única"}.Start();
            Application.quitting+=()=>{try{listener.Stop();}catch{}};
            return true;
        }

        static void Serve(string reply,string data){
            while(true){
                try{
                    using var client=listener.AcceptTcpClient();
                    var bytes=Encoding.ASCII.GetBytes(reply);client.GetStream().Write(bytes,0,bytes.Length);
#if UNITY_STANDALONE_OSX
                    // dataPath es …/App.app/Contents: abrir la app que ya está en marcha solo la trae al frente.
                    Process.Start("/usr/bin/open","\""+Path.GetDirectoryName(data)+"\"");
#endif
                }catch(ObjectDisposedException){return;}
                catch(Exception){if(listener==null||!listener.Server.IsBound)return;Thread.Sleep(100);}
            }
        }

        // Número de proceso del otro Treehouse, o 0 si quien responde no lo es.
        static int Ask(){
            try{
                using var client=new TcpClient();
                if(!client.ConnectAsync(IPAddress.Loopback,Port).Wait(1000))return 0;
                client.ReceiveTimeout=2000;
                using var reader=new StreamReader(client.GetStream(),Encoding.ASCII);
                string line=reader.ReadLine();
                return line!=null&&line.StartsWith(Hello)&&int.TryParse(line.Substring(Hello.Length),out int id)?id:0;
            }catch(Exception){return 0;}
        }

#if UNITY_STANDALONE_WIN
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string type,string title);
        [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
        [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr window,int command);
        [DllImport("user32.dll")]static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr window);
        static void RaiseWindow(int id){
            for(var w=FindWindowEx(IntPtr.Zero,IntPtr.Zero,"UnityWndClass",null);w!=IntPtr.Zero;w=FindWindowEx(IntPtr.Zero,w,"UnityWndClass",null)){
                GetWindowThreadProcessId(w,out uint owner);
                if(owner!=id)continue;
                if(IsIconic(w))ShowWindow(w,9);
                SetForegroundWindow(w);return;
            }
        }
#else
        static void RaiseWindow(int id){}   // en el Mac se trae al frente ella misma (Serve)
#endif
    }
}
#endif
