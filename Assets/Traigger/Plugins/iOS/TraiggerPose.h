#pragma once
#import <Vision/Vision.h>
#import <AVFoundation/AVFoundation.h>

// Un solo analizador de articulaciones para las cámaras de Mac, iPhone e iPad.
// El llamador reserva 58 números a cero y mantiene vivo el búfer durante la lectura.
static bool TTAnalyzePose(CVPixelBufferRef pixels, AVDepthData *depth, CGImagePropertyOrientation orientation,bool portrait,float *pose){
    VNDetectHumanBodyPoseRequest *request=[VNDetectHumanBodyPoseRequest new];
    VNImageRequestHandler *handler=[[VNImageRequestHandler alloc] initWithCVPixelBuffer:pixels orientation:orientation options:@{}];
    // Medimos el eje de cada palma con la misma imagen, sin abrir otra cámara.
    VNDetectHumanHandPoseRequest *hands=[VNDetectHumanHandPoseRequest new];
    hands.maximumHandCount=2;
    [handler performRequests:@[request,hands] error:nil];
    VNHumanBodyPoseObservation *person=request.results.firstObject;
    auto point=[&](VNHumanBodyPoseObservationJointName name){
        VNRecognizedPoint *p=[person recognizedPointForJointName:name error:nil];
        return p.confidence>.45f ? p : (VNRecognizedPoint *)nil;
    };
    auto l=point(VNHumanBodyPoseObservationJointNameLeftShoulder);
    auto r=point(VNHumanBodyPoseObservationJointNameRightShoulder);

    bool valid=l && r && fabs(l.x-r.x)>.06;
    if(valid){
        // Corregir la relación de aspecto antes de medir ángulos. La izquierda es la de pantalla.
        float aspect=(float)CVPixelBufferGetWidth(pixels)/CVPixelBufferGetHeight(pixels);
        if(portrait)aspect=1/aspect;
        auto arm=[&](int i,VNRecognizedPoint *s,VNRecognizedPoint *e,VNRecognizedPoint *w){
            if(!e)return;
            float side=i==1 ? -1 : 1;
            float dx=(e.x-s.x)*aspect,dy=e.y-s.y;
            if(hypotf(dx,dy)<.035f)return;
            // Conservar el signo al acercar el codo al torso y no invertirlo al levantarlo.
            float upper=atan2f(side*dx,-dy)*57.29578f;
            pose[i]=upper< -120 ? upper+360 : upper;
            pose[i+1]=pose[i];
            pose[i+2]=1;
            if(w && hypotf((w.x-e.x)*aspect,w.y-e.y)>.035f){
                float angle=atan2f(side*(w.x-e.x)*aspect,e.y-w.y)*57.29578f;
                pose[i+1]=angle< -125 ? angle+360 : angle;
                pose[i+2]=2;
                // Asociar por cercanía a la muñeca, sin depender de la lateralidad de la cámara.
                float best=.095f;
                for(VNHumanHandPoseObservation *hand in hands.results){
                    auto wrist=[hand recognizedPointForJointName:VNHumanHandPoseObservationJointNameWrist error:nil];
                    auto middle=[hand recognizedPointForJointName:VNHumanHandPoseObservationJointNameMiddleMCP error:nil];
                    if(wrist.confidence<.55 || middle.confidence<.55)continue;
                    float distance=hypotf((wrist.x-w.x)*aspect,wrist.y-w.y);
                    float hx=(middle.x-wrist.x)*aspect,hy=middle.y-wrist.y;
                    if(distance>=best || hypotf(hx,hy)<.018f)continue;
                    best=distance;
                    int palm=i==1 ? 7 : 9;
                    pose[palm]=atan2f(side*hx,-hy)*57.29578f;
                    pose[palm+1]=1;
                    // Medir la curva de los cuatro dedos del avatar en la imagen.
                    auto curl=[&](VNHumanHandPoseObservationJointName base,VNHumanHandPoseObservationJointName mid,VNHumanHandPoseObservationJointName tip){
                        auto a=[hand recognizedPointForJointName:base error:nil];
                        auto b=[hand recognizedPointForJointName:mid error:nil];
                        auto c=[hand recognizedPointForJointName:tip error:nil];
                        if(a.confidence<.45||b.confidence<.45||c.confidence<.45)return 0.f;
                        float x=(b.x-a.x)*aspect,y=b.y-a.y,u=(c.x-b.x)*aspect,v=c.y-b.y;
                        return fminf(1,atan2f(fabsf(x*v-y*u),x*u+y*v)/2.f);
                    };
                    int start=i==1?24:28;
                    pose[i==1?32:33]=1;
                    pose[start+0]=curl(VNHumanHandPoseObservationJointNameThumbMP,VNHumanHandPoseObservationJointNameThumbIP,VNHumanHandPoseObservationJointNameThumbTip);
                    pose[start+1]=curl(VNHumanHandPoseObservationJointNameIndexMCP,VNHumanHandPoseObservationJointNameIndexPIP,VNHumanHandPoseObservationJointNameIndexTip);
                    pose[start+2]=curl(VNHumanHandPoseObservationJointNameMiddleMCP,VNHumanHandPoseObservationJointNameMiddlePIP,VNHumanHandPoseObservationJointNameMiddleTip);
                    pose[start+3]=curl(VNHumanHandPoseObservationJointNameLittleMCP,VNHumanHandPoseObservationJointNameLittlePIP,VNHumanHandPoseObservationJointNameLittleTip);

                }
            }
        };
        // Si sólo una extremidad tiene profundidad, las demás conservan la postura de reposo.
        pose[11]=pose[13]=.12f;pose[12]=pose[14]=.35f;
        pose[0]=atan2f((r.y-l.y)*(r.x>l.x?1:-1),fabs(r.x-l.x)*aspect)*57.29578f;
        arm(l.x<r.x?1:4,l,point(VNHumanBodyPoseObservationJointNameLeftElbow),point(VNHumanBodyPoseObservationJointNameLeftWrist));
        arm(l.x<r.x?4:1,r,point(VNHumanBodyPoseObservationJointNameRightElbow),point(VNHumanBodyPoseObservationJointNameRightWrist));
    }
    // Separar izquierda y derecha de pantalla una sola vez, incluso al cruzar las manos.
    if(valid){
        VNHumanBodyPoseObservationJointName names[]={
            VNHumanBodyPoseObservationJointNameLeftShoulder,
            VNHumanBodyPoseObservationJointNameLeftElbow,
            VNHumanBodyPoseObservationJointNameLeftWrist,
            VNHumanBodyPoseObservationJointNameLeftHip,
            VNHumanBodyPoseObservationJointNameLeftKnee,
            VNHumanBodyPoseObservationJointNameLeftAnkle,
            VNHumanBodyPoseObservationJointNameRightShoulder,
            VNHumanBodyPoseObservationJointNameRightElbow,
            VNHumanBodyPoseObservationJointNameRightWrist,
            VNHumanBodyPoseObservationJointNameRightHip,
            VNHumanBodyPoseObservationJointNameRightKnee,
            VNHumanBodyPoseObservationJointNameRightAnkle};
        for(int j=0;j<12;j++){
            int slot=l.x<r.x?j:(j+6)%12;
            auto p=point(names[j]);
            if(p){pose[34+2*slot]=p.x;pose[35+2*slot]=p.y;}
        }
        // Si falla la estimación 3D, se mantiene la lectura 2D de arriba.
        if(@available(iOS 17.0,macOS 14.0,*)){
            VNDetectHumanBodyPose3DRequest *request3=[[VNDetectHumanBodyPose3DRequest alloc] init];
            VNImageRequestHandler *h3=depth?[[VNImageRequestHandler alloc] initWithCVPixelBuffer:pixels depthData:depth orientation:orientation options:@{}]:handler;
            [h3 performRequests:@[request3] error:nil];
            VNHumanBodyPose3DObservation *obs=request3.results.firstObject;
            VNHumanBodyPose3DObservationJointName keys[]={
            VNHumanBodyPose3DObservationJointNameLeftShoulder,
            VNHumanBodyPose3DObservationJointNameLeftElbow,
            VNHumanBodyPose3DObservationJointNameLeftWrist,
            VNHumanBodyPose3DObservationJointNameLeftHip,
            VNHumanBodyPose3DObservationJointNameLeftKnee,
            VNHumanBodyPose3DObservationJointNameLeftAnkle,
            VNHumanBodyPose3DObservationJointNameRightShoulder,
            VNHumanBodyPose3DObservationJointNameRightElbow,
            VNHumanBodyPose3DObservationJointNameRightWrist,
            VNHumanBodyPose3DObservationJointNameRightHip,
            VNHumanBodyPose3DObservationJointNameRightKnee,
            VNHumanBodyPose3DObservationJointNameRightAnkle};
            // Asociar por posición proyectada y descartar articulaciones ocultas o de otra persona.
            auto a=[obs pointInImageForJointName:keys[0] error:nil];
            auto b=[obs pointInImageForJointName:keys[6] error:nil];
            if(a&&b)for(int side=0;side<2;side++){
                int offset=((a.x<b.x)==(side==0))?0:6;
                for(int leg=0;leg<2;leg++){
                    simd_float3 p[3];bool ok=true;
                    for(int k=0;k<3;k++){
                        int j=3*leg+k,slot=34+12*side+2*j;
                        simd_float4x4 m;
                        auto projected=[obs pointInImageForJointName:keys[offset+j] error:nil];
                        if(!projected||pose[slot]<=0||hypot(projected.x-pose[slot],projected.y-pose[slot+1])>.13||
                           ![obs getCameraRelativePosition:&m forJointName:keys[offset+j] error:nil]){ok=false;break;}
                        p[k]=m.columns[3].xyz;
                    }
                    if(!ok)continue;
                    auto u=p[1]-p[0],v=p[2]-p[1];
                    if(!(simd_length(u)>.04&&simd_length(v)>.04))continue;
                    pose[15]=depth?2:1;
                    if(!leg){
                        pose[11+side*2]=simd_normalize(u).z;
                        pose[12+side*2]=simd_normalize(v).z;

                    }else{
                        int i=16+4*side;
                        pose[i]=atan2f(u.z,-u.y)*57.29578f;
                        pose[i+1]=atan2f(v.z,-v.y)*57.29578f;
                        pose[i+2]=atan2f((side?1:-1)*u.x,-u.y)*57.29578f;
                        pose[i+3]=1;
                    }
                }
            }
        }
    }
    return valid;
}
