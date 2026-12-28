// Skins 3D: color + mapa de normales con una luz suave desde delante, sombra en dos tonos (estilo anime) y un
// borde de luz. No depende de las luces de la escena (el estudio es 2D y no tiene).
Shader "Traigger/Skin3D" {
    Properties {
        _FabricTex ("Tejido", 2D) = "white" {}
        _FabricFit ("Tamaño y posición de la tela", Vector) = (0,0,0,0)

        _MainTex ("Color", 2D) = "white" {}
        _BumpMap ("Normales", 2D) = "bump" {}
        _ClosedTex ("Ojos cerrados", 2D) = "white" {}
        _BlinkMask ("Máscara (R ojo derecho, G ojo izquierdo, B boca)", 2D) = "black" {}
        _BlinkR ("Parpadeo derecho", Range(0,1)) = 0
        _BlinkL ("Parpadeo izquierdo", Range(0,1)) = 0
        _MouthClosed ("Boca cerrada", Range(0,1)) = 0
        _MaskMap ("PBR: R metal, G oclusión, A suavidad (HDRP)", 2D) = "white" {}
        _EmissiveTex ("Emisión", 2D) = "black" {}
        _UsePBR ("Usar PBR", Float) = 0
        _Roughness ("Kemono · rugosidad (0 desactiva)", Float) = 0
        [HideInInspector] _Drape ("Inercia de la tela", Vector) = (0,0,0,0)
        [HideInInspector] _Covered ("Prendas visibles", Vector) = (0,0,0,0)
        _KouPart ("Kou · zona del personaje", Float) = 0
        _Shoes ("Calzado con color por vértice", Float) = 0
        _PrintTex ("Estampado", 2D) = "white" {}
        _ShirtRGB ("Camiseta", Vector) = (.29,.50,.68,1)
        _ShortsRGB ("Pantalón (a = cuánto se tiñe)", Vector) = (1,1,1,0)
        _PrintFit ("Tamaño y altura", Vector) = (1,1,0,0)
        _PrintMode ("Estampado 0 liso, 1 huella, 2 imagen", Float) = 0
        _Shade ("Sombra", Range(0,1)) = 0.72
        _Rim ("Borde de luz", Range(0,1)) = 0.25
        _Real ("Luz con volumen: cielo, suelo, brillo y sombra por vértice", Range(0,1)) = 0
        _Calm ("Luz suave para texturas con luces pintadas", Range(0,1)) = 0
    }
    SubShader {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass {
            Cull Back ZWrite On
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
 #include "Assets/Traigger/Runtime/Fabric.cginc"
            sampler2D _MainTex, _BumpMap, _ClosedTex, _BlinkMask, _MaskMap, _EmissiveTex; float _UsePBR; float4 _MainTex_ST; float _Shade, _Rim, _BlinkR, _BlinkL, _MouthClosed;
            sampler2D _PrintTex;
            float _KouPart, _Roughness, _Shoes, _PrintMode, _Calm, _Real;
            float4 _ShirtRGB, _ShortsRGB, _PrintFit, _Covered, _Drape;
            struct appdata { float4 vertex:POSITION; float3 normal:NORMAL; float4 tangent:TANGENT; float2 uv:TEXCOORD0; float4 chest:TEXCOORD1; float4 tint:COLOR; };
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 n:TEXCOORD1; float3 t:TEXCOORD2; float3 b:TEXCOORD3; float3 view:TEXCOORD4; float4 chest:TEXCOORD5; float4 tint:COLOR; };
            v2f vert(appdata v) {
                // Solo se abomban los bordes libres. El cuello y la cintura quedan fijos.
                if(_KouPart==4 || _KouPart==5){
                    float3 p=v.chest.xyz;
                    float side=p.x>0?_Drape.y:_Drape.z;
                    float edge=_KouPart==4 ? max((1-smoothstep(.606,.728,p.y))*_Drape.x,
                        smoothstep(.145,.215,abs(p.x))*side) :
                        (1-smoothstep(.36,.485,p.y))*smoothstep(.012,.065,abs(p.x))*side;
                    // Desplazamiento hacia fuera limitado a seis milímetros en el modelo.
                    float ripple=.7+.3*sin(78*p.x+48*p.z+19*p.y+side*3);
                    v.vertex.xyz+=normalize(v.normal)*(.006*edge*ripple);
                }
                v2f o; o.chest=v.chest; o.tint=v.tint; o.pos=UnityObjectToClipPos(v.vertex); o.uv=TRANSFORM_TEX(v.uv,_MainTex);
                o.n=UnityObjectToWorldNormal(v.normal); o.t=UnityObjectToWorldDir(v.tangent.xyz); o.b=cross(o.n,o.t)*v.tangent.w;
                o.view=normalize(_WorldSpaceCameraPos-mul(unity_ObjectToWorld,v.vertex).xyz); return o;
            }
            // El canal UV adicional se calcula en la pose de reposo y sigue el movimiento de la tela.
            float4 printInk(float3 chest){
                // La camiseta mira a cámara tras un giro de 180 grados.
                float2 uv=float2(-chest.x-_PrintFit.w,chest.y-.733-_PrintFit.z)*_PrintFit.xy+.5;
                // Calcular las derivadas antes de recortar. Un salto de UV puede muestrear
                // el promedio de la imagen entera y dibujar una línea en el borde del rectángulo.
                float2 dx=ddx(uv),dy=ddy(uv);
                if(chest.z<.028 || abs(chest.x)>.133 || any(abs(uv-.5)>.5))return 0;
                if(_PrintMode>1.5){
                    float4 ink=tex2Dgrad(_PrintTex,uv,dx,dy);
                    float2 border=min(uv,1-uv)/max(abs(dx)+abs(dy),.00001);
                    return ink*saturate(min(border.x,border.y));
                }
                // Huella de ejemplo. Los bordes se suavizan según el tamaño en pantalla.
                float2 p=uv*2-1;
                p.x=abs(p.x);
                float pad=length((p-float2(.17,-.37))*float2(1,1.12))-.37;
                pad=min(pad,length(p-float2(0,-.17))-.34);
                float toes=min(length((p-float2(.24,.54))*float2(1,.79))-.19,
                               length((p-float2(.65,.22))*float2(1,.80))-.17);
                float d=min(pad,toes);
                float aa=max(fwidth(d),.002);
                return float4(lerp(float3(1,.96,.85),float3(.22,.83,.94),step(pad,toes)),1-smoothstep(-aa,aa,d));
            }
            // Colores de la ficha. Las marcas usan la posición de reposo y siguen el rig.
            float3 kouColor(float3 src,float3 p,float2 uv){
                float x=abs(p.x), y=p.y, z=p.z;
                float3 ink=float3(.18,.15,.095);
                // El tinte del pelo está fijado al mapa UV original, independientemente de la longitud.
                if(_KouPart==1)return src;
                if(_KouPart==2){
                    // El iris sigue la propia textura del ojo al girar y parpadear.
                    float2 q=(uv-float2(.50,.502))/float2(.075,.087);
                    float radius=length(q);
                    if(radius>1.22)return src;
                    float3 deep=float3(.03,.15,.21);
                    float3 iris=lerp(float3(.014,.255,.30),float3(.11,.925,.814),smoothstep(-.46,.46,-q.y));
                    iris=lerp(iris,deep,smoothstep(.88,.985,radius));
                    float pupil=length((q-float2(0,.04))*float2(1.17,1));
                    iris=lerp(iris,deep,1-smoothstep(.335,.39,pupil));
                    float shine=length(q-float2(.36,.54));
                    float dotLight=length(q-float2(-.37,-.43));
                    float spark=max(1-smoothstep(.26,.31,shine),1-smoothstep(.07,.105,dotLight));
                    return lerp(lerp(iris,float3(1,1,.99),spark),float3(1,.995,.98),smoothstep(.97,1.04,radius));
                }
                if(_KouPart==4){
                    // Cuello, puños y dobladillo azul marino.
                    float collar=length(float2(x,y-.913)*float2(1,1.66));
                    float trim=max(1-smoothstep(.067,.07,collar),smoothstep(.211,.214,x));
                    trim=max(trim,1-smoothstep(.582,.586,y-.022*saturate(x/.14)));
                    return _ShirtRGB.rgb*lerp(float3(1,1,1),float3(.414,.59,.618),trim);
                }
                if(_KouPart==5){
                    // Color elegido: conserva la raya clara/oscura del original en la misma proporción.
                    float3 shorts=lerp(float3(.92,.983,.968),float3(.70,.905,.902),smoothstep(.34,.342,y));
                    return lerp(shorts,_ShortsRGB.rgb*shorts/float3(.92,.983,.968),_ShortsRGB.a);
                }
                if(_KouPart!=3)return src;
                float3 cream=float3(1,.917,.67), white=float3(1,.979,.903), cinnamon=float3(.71,.51,.37);
                // Las puntas canela siguen los bordes de la oreja y de la cola.
                if(y>1.215 && x>.095){
                    float tip=y+.57*(x-.2)-1.345-.018*abs(frac(x*65)*2-1);
                    float inner=smoothstep(.112,.19,src.r-src.g)*(1-smoothstep(.67,.8,src.g));
                    float3 ear=lerp(cream,float3(.94,.65,.58),inner);
                    // Pelito claro dentro de las orejas, visible solo en la zona rosa.
                    float fringe=1.294+.037*abs(frac(x*46+y*8)*2-1);
                    float fluff=(1-smoothstep(fringe,fringe+.003,y))*(1-smoothstep(.183,.205,x));
                    ear=lerp(ear,white,inner*fluff);
                    return lerp(ear,cinnamon,smoothstep(-.003,.003,tip));
                }
                if(z<-.18 && y<.84){
                    float tuft=abs(frac(atan2(x,y-.62)*2.1)*2-1);
                    return lerp(cream,cinnamon,smoothstep(.536,.54,-z+.066*(tuft-.5)));
                }
                if(y<.94 || y>1.25)return src;
                if(x>.179 && z<.075)return lerp(white,cream,smoothstep(.96,1.005,y));
                if(z<.08)return src;
                // La lengua, la cavidad oral y los dientes ocupan islas UV distintas del hocico.
                if(x<.065 && y<1.035 && y>.94){
                    float2 atlas=float2(uv.x,1-uv.y);
                    float3 mouth=float3(.55,.135,.205);
                    if(atlas.x>.24 && atlas.x<.4 && atlas.y>.39 && atlas.y<.53){
                        // La punta conserva su color rosa al desplegarse, también en los bordes.
                        if(z>.109 && x<.030 && atlas.x>.271 && atlas.x<.365 && atlas.y>.411 && atlas.y<.503){
                            float tip=smoothstep(.115,.155,z);
                            float groove=(1-smoothstep(0,.0018,x))*smoothstep(.134,.15,z);
                            return lerp(mouth,float3(1,.46,.56),tip)*(1-.105*groove);
                        }
                        float top=.998-.009*pow(x/.022,2);
                        float3 pink=lerp(float3(1,.59,.65),float3(.94,.31,.48),smoothstep(.988,1.0,y));
                        return lerp(pink,mouth,smoothstep(top-.001,top+.001,y));
                    }
                    if(atlas.x>.51 && atlas.x<.80 && atlas.y>.38 && atlas.y<.56)
                        return lerp(float3(.82,.43,.45),float3(1,.992,.962),smoothstep(.68,.87,src.g));
                    if(atlas.y<.15 && z<.16)return mouth;
                }
                // Conserva pestañas y nariz.
                if(src.r<.74 || src.g<.67)return src;
                float3 fur=lerp(white,cream,smoothstep(1.02,1.034,y+.027*saturate(x/.11)));
                float blush=length((float2(x,y)-float2(.107,1.03))/float2(.047,.017));
                fur=lerp(fur,float3(1,.63,.54),.45*(1-smoothstep(.12,1,blush)));
                // Bigotes cortos y sonrisa felina que se deforman con la expresión.
                float w=x-.095;
                // El trazo superior queda por debajo de la transición al pelaje blanco.
                float whiskerY=y+.023;
                float whisker=min(abs(whiskerY-1.014+.22*w),abs(whiskerY-1.005+.5*w));
                float whiskerInk=(1-smoothstep(.0005,.0017,whisker))*smoothstep(.073,.086,x)*(1-smoothstep(.096,.114,x));
                fur=lerp(fur,float3(.56,.391,.25),whiskerInk*.78);
                if(x<.043 && z>.154 && y<1.005 && uv.y>.694){
                    float lip=.987+.006*pow(abs((x-.017)/.019),2);
                    // La línea central se difumina antes de llegar a las comisuras.
                    float smile=(1-smoothstep(.00025,.00145,abs(y-lip)))*(1-smoothstep(.011,.024,x));
                    fur=lerp(fur,float3(.46,.29,.21),smile*.63);
                }
                // Tirita blanca sobre el puente del hocico.
                if(z>.166 && x<.033 && abs(y-1.041)<.011){
                    float border=max(x-.029,abs(y-1.041)-.008);
                    fur=lerp(fur,lerp(white,ink,.65*smoothstep(-.002,0,border)),1-smoothstep(0,.0016,border));
                }
                return fur;
            }
            // Luz de estudio en espacio lineal. GGX para el reflejo, sombra suave en dos tonos para el pelaje.
            float3 kemono(float3 base,float3 n,float3 v,float3 l,float4 mask,float3 emission,float contour,float velvet){
                #ifdef UNITY_COLORSPACE_GAMMA
                    base=GammaToLinearSpace(base);
                    emission=GammaToLinearSpace(emission);
                #endif
                float3 h=normalize(l+v);
                float nl=saturate(dot(n,l)), nv=max(.02,saturate(dot(n,v)));
                float nh=saturate(dot(n,h)), vh=saturate(dot(v,h));
                float rough=clamp(_Roughness+(.5-mask.a)*.32,.23,.96);
                rough=lerp(rough,.84,velvet);
                float a2=pow(rough,4);
                float denom=nh*nh*(a2-1)+1;
                float D=a2/(UNITY_PI*denom*denom);
                float k=(rough+1)*(rough+1)*.125;
                float visibility=.25/(lerp(nv,1,k)*lerp(nl,1,k));
                float3 f0=lerp(float3(.04,.04,.04),base,mask.r);
                float3 F=f0+(1-f0)*pow(1-vh,5);
                float3 spec=D*visibility*F*nl;
                float band=smoothstep(-.16,.19,dot(n,l));
                float3 fill=lerp(float3(.44,.49,.61),float3(.70,.72,.76),band);
                float3 diffuse=base*(1-mask.r)*(1-F)*(fill*lerp(1,mask.g,.8)+nl*float3(.52,.48,.43));
                float3 edge=lerp(base,float3(.5,.75,1),.18)*pow(1-nv,3)*_Rim;
                // Reflejo contenido y contorno tostado en los ángulos rasantes.
                float3 result=diffuse+spec/(1+spec)*(_KouPart==2 ? .96 : .63)+edge*.35+emission;
                // Conservar el brillo de la tela. La piel recibe una luz más difusa.
                if(_KouPart>=4)result+=base*pow(1-nv,2)*(.09+.14*nl);
                // Acabado de melocotón. La luz se abre hacia los bordes sin dibujar pelo.
                float grazing=(1-nv)*(1-nv);
                float3 softLight=lerp(base,sqrt(saturate(base)),.48);
                result+=softLight*velvet*grazing*(.19+.23*band);
                float outline=1-smoothstep(.035,.18,nv);
                result=lerp(result,float3(.055,.032,.018),outline*(.72-.33*velvet)*contour);
                #ifdef UNITY_COLORSPACE_GAMMA
                    result=LinearToGammaSpace(result);
                #endif
                return result;
            }
            fixed4 frag(v2f i):SV_Target {
                // Coordenadas del cuerpo en reposo, en metros. Se conservan al girar los huesos.
                // Dejamos piel bajo los bordes para que no se abra un hueco al mover la tela.
                if(_KouPart==3 && i.chest.w<.5){
                    float3 p=i.chest.xyz;
                    float x=abs(p.x);
                    bool torso=p.y>.623 && p.y<.89 && x<.128;
                    bool manga=p.y>.77 && p.y<.916 && x>.064 && x<.196;
                    bool pantalon=p.y>.403 && p.y<.64 && x<.16 && p.z>-.175;
                    bool zapato=p.y<.094 && x<.131 && p.z>-.096;
                    if((_Covered.x>.5 && (torso||manga) && p.z>-.175) ||
                       (_Covered.y>.5 && pantalon) || (_Covered.z>.5 && zapato)) discard;
                }
                fixed4 color=tex2D(_MainTex,i.uv);
                // Parpadeo: la textura de ojos cerrados se mezcla solo dentro de la máscara de cada ojo.
                // Lo mismo para la boca cerrada (canal B).
                float3 zones=tex2D(_BlinkMask,i.uv).rgb;
                float closed=saturate(zones.r*_BlinkR+zones.g*_BlinkL+zones.b*_MouthClosed);
                if(closed>0.001) color.rgb=lerp(color.rgb,tex2D(_ClosedTex,i.uv).rgb,closed);
                float3 tn=UnpackNormal(tex2D(_BumpMap,i.uv));
                float3 n=normalize(tn.x*normalize(i.t)+tn.y*normalize(i.b)+tn.z*normalize(i.n));
                float3 light=normalize(float3(-0.35,0.55,-0.75));          // desde delante, arriba a la izquierda
                if(_Roughness>0){
                    float3 eye=normalize(i.view);
                    if(_Shoes>.5)return float4(kemono(i.tint.rgb,normalize(i.n),eye,light,float4(0,1,0,.5),0,1,0),1);
                    if(_KouPart>0)color.rgb=kouColor(color.rgb,i.chest.xyz,i.uv);
                    if(_KouPart==4 || _KouPart==5){
                        // La copia única va delante. El patrón repetido cubre también la espalda.
                        float3 p=i.chest.xyz;
                        float2 fabricPoint=float2(-p.x,p.y-(_KouPart==4?.733:.45))/(_KouPart==4?.34:.32);
                        float3 dyed=fabricColor(color.rgb,fabricPoint,1);
                        if(_FabricFit.x<0||p.z>0)color.rgb=dyed;
                    }
                    if(_PrintMode>.5){
                        float4 ink=printInk(i.chest.xyz);
                        color.rgb=color.rgb*(1-ink.a)+ink.rgb*(_PrintMode>1.5?1:ink.a);
                    }
                    float4 packedMask=_UsePBR>.5?tex2D(_MaskMap,i.uv):float4(0,1,0,.5);
                    // Evitar que el borde de luz vuelva a dibujar una raya negra al sonreír.
                    float2 muzzle=(abs(i.chest.xy-float2(0,.989)))/float2(.048,.019);
                    float corner=(_KouPart==3 && i.chest.z>.15 && i.uv.y>.694) ?
                        (1-smoothstep(.9,1.2,max(muzzle.x,muzzle.y)))*smoothstep(.009,.021,abs(i.chest.x)) : 0;
                    // Evitar la boca, la nariz, los ojos y las almohadillas de las manos.
                    float velvet=0;
                    if(_KouPart==3){
                        float3 p=i.chest.xyz;
                        float muzzleZone=1-smoothstep(.78,1.15,length((p.xy-float2(0,1.014))/float2(.073,.055)));
                        float palm=smoothstep(.30,.345,abs(p.x))*(1-smoothstep(.945,.98,p.y));
                        velvet=(1-muzzleZone)*(1-palm)*smoothstep(.13,.5,color.r);
                    }
                    return float4(kemono(color.rgb,n,eye,light,packedMask,tex2D(_EmissiveTex,i.uv).rgb,1-corner,velvet),1);
                }
                if(_Real>.5){
                    // Materiales reales: luz principal, cielo y suelo, reflejo según la suavidad y sombra de contacto (color de vértice).
                    float4 surface=tex2D(_MaskMap,i.uv);
                    float3 key=normalize(float3(-.55,.62,-.56)),toEye=normalize(i.view),base=color.rgb;
                    #ifdef UNITY_COLORSPACE_GAMMA
                    base=GammaToLinearSpace(base);
                    #endif
                    float ao=i.tint.r*surface.g,direct=saturate(dot(n,key));
                    float3 ambient=lerp(float3(.20,.155,.13),float3(.50,.55,.64),n.y*.5+.5);
                    ambient+=float3(.16,.14,.12)*saturate(dot(n,normalize(float3(.7,.1,-.7))));   // relleno desde el otro lado
                    float power=exp2(surface.a*9+1);
                    float spec=pow(saturate(dot(n,normalize(key+toEye))),power)*(power+8)*.04*lerp(.03,.09,surface.a);
                    float graze=pow(1-saturate(dot(n,toEye)),4)*lerp(.05,.30,surface.a);
                    float3 real=base*(ambient*ao+float3(1.02,.95,.84)*direct*lerp(.55,1,ao))+(spec*float3(1,.97,.9)+graze*float3(.5,.57,.68))*ao;
                    #ifdef UNITY_COLORSPACE_GAMMA
                    real=LinearToGammaSpace(real);
                    #endif
                    return fixed4(saturate(real),1);
                }
                float lambert=dot(n,light)*0.5+0.5;
                float tone=lerp(_Shade,1,smoothstep(0.42,0.52,lambert));   // dos tonos con transición suave
                float3 view=normalize(i.view);
                float rim=pow(1-saturate(dot(n,view)),3)*_Rim;
                float3 albedo=color.rgb,extra=0;
                if(_UsePBR>0.5){
                    // PBR (mapa de máscara de HDRP / Substance): oclusión, metal y suavidad como brillo de la luz; más la emisión.
                    float4 mask=tex2D(_MaskMap,i.uv);
                    float metal=mask.r,occlusion=mask.g,smooth=mask.a;
                    float3 h=normalize(light+view);
                    float shine=exp2(smooth*8+2);
                    float highlight=pow(saturate(dot(n,h)),shine)*(0.15+smooth*0.6);
                    float3 specColor=lerp(float3(0.04,0.04,0.04),albedo,metal)*(0.4+metal);
                    albedo*=lerp(1,occlusion,0.85)*(1-metal*0.6);
                    extra=highlight*specColor*(0.5+metal)+tex2D(_EmissiveTex,i.uv).rgb;
                }
                float3 lit=albedo*tone+rim+extra;
                if(_Calm>0){
                    // La textura ya trae sus luces: no llegar al 100 %, dar volumen gradual con sombra algo más
                    // saturada y teñir el borde con el propio color en vez de sumar blanco.
                    float form=smoothstep(.25,.95,lambert);
                    float3 deep=albedo*lerp(albedo,float3(1,1,1),.55);
                    float3 calm=lerp(deep*float3(.86,.79,.78),albedo*float3(.96,.945,.92),form)+albedo*rim*.16+extra;
                    calm=saturate(lerp(dot(calm,float3(.3,.59,.11)).xxx,calm,1.22));
                    lit=lerp(lit,calm,_Calm);
                }
                return fixed4(lit,1);
            }
            ENDCG
        }
    }
}
