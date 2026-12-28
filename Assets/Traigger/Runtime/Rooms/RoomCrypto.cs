using System;
using System.Security.Cryptography;
namespace Traigger.Rooms {
    // Cifrado de las salas privadas: todo paquete va cifrado (AES-128-CTR) y autenticado (HMAC-SHA256, 16 bytes) con
    // claves derivadas del secreto de 128 bits de la invitación. Solo primitivas estándar de .NET (sin cripto propia):
    // AesGcm/X25519 no funcionan en el Mono de Unity en todas las plataformas. Siguiente paso: X25519 por pareja
    // (CryptoKit / libsodium) para tener secreto hacia delante.
    public sealed class RoomCrypto : IDisposable {
        public const int HeaderSize=24, TagSize=16;
        public static readonly byte[] Magic={(byte)'T',(byte)'R',1};
        readonly byte[] macKey; readonly ICryptoTransform block; readonly Aes aes;
        public readonly byte[] RoomTag=new byte[8];
        public RoomCrypto(byte[] secret){
            if(secret==null||secret.Length!=16)throw new ArgumentException("La clave de sala debe tener 128 bits");
            using(var h=new HMACSHA256(secret)){
                var enc=h.ComputeHash(Text("traigger-room-enc"));macKey=h.ComputeHash(Text("traigger-room-mac"));
                Buffer.BlockCopy(h.ComputeHash(Text("traigger-room-tag")),0,RoomTag,0,8);
                aes=Aes.Create();aes.Mode=CipherMode.ECB;aes.Padding=PaddingMode.None;aes.Key=Slice(enc,16);block=aes.CreateEncryptor();
            }
        }
        // [T R 1][etiqueta de sala 8][emisor 4][secuencia 8][tipo 1][cifrado...][etiqueta HMAC 16]
        public byte[] Seal(uint sender,ulong seq,byte type,byte[] plain){
            var p=new byte[HeaderSize+plain.Length+TagSize];
            Buffer.BlockCopy(Magic,0,p,0,3);Buffer.BlockCopy(RoomTag,0,p,3,8);
            WriteU32(p,11,sender);WriteU64(p,15,seq);p[23]=type;
            Ctr(sender,seq,plain,0,p,HeaderSize,plain.Length);
            using(var h=new HMACSHA256(macKey)){var t=h.ComputeHash(p,0,HeaderSize+plain.Length);Buffer.BlockCopy(t,0,p,HeaderSize+plain.Length,TagSize);}
            return p;
        }
        // Devuelve null si el paquete no es de esta sala o ha sido manipulado.
        public byte[] Open(byte[] p,int length,out uint sender,out ulong seq,out byte type){
            sender=0;seq=0;type=0;
            if(length<HeaderSize+TagSize||length>p.Length||p[0]!=Magic[0]||p[1]!=Magic[1]||p[2]!=Magic[2])return null;
            for(int i=0;i<8;i++)if(p[3+i]!=RoomTag[i])return null;
            int n=length-HeaderSize-TagSize;
            using(var h=new HMACSHA256(macKey)){
                var t=h.ComputeHash(p,0,HeaderSize+n);int diff=0;
                for(int i=0;i<TagSize;i++)diff|=t[i]^p[HeaderSize+n+i];
                if(diff!=0)return null;
            }
            sender=ReadU32(p,11);seq=ReadU64(p,15);type=p[23];
            var plain=new byte[n];Ctr(sender,seq,p,HeaderSize,plain,0,n);return plain;
        }
        public static bool SameRoom(byte[] p,int length,byte[] tag){
            if(length<HeaderSize+TagSize||p[0]!=Magic[0]||p[1]!=Magic[1])return false;
            for(int i=0;i<8;i++)if(p[3+i]!=tag[i])return false;return true;
        }
        void Ctr(uint sender,ulong seq,byte[] src,int so,byte[] dst,int dO,int n){
            var counter=new byte[16];var ks=new byte[16];
            WriteU32(counter,0,sender);WriteU64(counter,4,seq);
            for(int i=0,b=0;i<n;i+=16,b++){
                WriteU32(counter,12,(uint)b);block.TransformBlock(counter,0,16,ks,0);
                for(int j=0;j<16&&i+j<n;j++)dst[dO+i+j]=(byte)(src[so+i+j]^ks[j]);
            }
        }
        public static byte[] NewSecret(){var s=new byte[16];using(var r=RandomNumberGenerator.Create())r.GetBytes(s);return s;}
        public static uint NewId(){var s=new byte[4];using(var r=RandomNumberGenerator.Create())r.GetBytes(s);return ReadU32(s,0)|1;}
        static byte[] Text(string s)=>System.Text.Encoding.UTF8.GetBytes(s);
        static byte[] Slice(byte[] a,int n){var r=new byte[n];Buffer.BlockCopy(a,0,r,0,n);return r;}
        public static void WriteU32(byte[] b,int o,uint v){b[o]=(byte)(v>>24);b[o+1]=(byte)(v>>16);b[o+2]=(byte)(v>>8);b[o+3]=(byte)v;}
        public static uint ReadU32(byte[] b,int o)=>(uint)(b[o]<<24|b[o+1]<<16|b[o+2]<<8|b[o+3]);
        static void WriteU64(byte[] b,int o,ulong v){WriteU32(b,o,(uint)(v>>32));WriteU32(b,o+4,(uint)v);}
        static ulong ReadU64(byte[] b,int o)=>(ulong)ReadU32(b,o)<<32|ReadU32(b,o+4);
        public static string ToBase64Url(byte[] b)=>Convert.ToBase64String(b).TrimEnd('=').Replace('+','-').Replace('/','_');
        public static byte[] FromBase64Url(string s){s=s.Replace('-','+').Replace('_','/');while(s.Length%4!=0)s+="=";return Convert.FromBase64String(s);}
        public void Dispose(){block.Dispose();aes.Dispose();}
    }
}
