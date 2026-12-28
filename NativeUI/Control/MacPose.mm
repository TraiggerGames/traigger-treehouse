#import "../../Assets/Traigger/Plugins/iOS/TraiggerPose.h"

// La webcam normal aporta imagen, sin fingir que tiene un sensor TrueDepth.
extern "C" int TTMacPose(CVPixelBufferRef pixels,float *out){
    @autoreleasepool {
        return TTAnalyzePose(pixels,nil,kCGImagePropertyOrientationUpMirrored,false,out);
    }
}
