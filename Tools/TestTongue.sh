#!/bin/sh
# Ejecutar desde la raíz en macOS. Usa la implementación real con fotogramas sintéticos.
set -eu
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
echo 'import Foundation
import CoreVideo' >"$work/testTT.swift"
sed -n '/^struct TraiggerTongueEstimate {/,/^}/p' Assets/Traigger/Plugins/Apple/TraiggerCapture.swift >>"$work/testTT.swift"
cat >>"$work/testTT.swift" <<'SWIFT'
// Simular la misma boca con labios, un destello rosado y dos extensiones de lengua.
var buffer: CVPixelBuffer?
precondition(CVPixelBufferCreate(nil,200,200,kCVPixelFormatType_32BGRA,nil,&buffer)==0)
let b = buffer!
func score(_ rows: Int) -> Float {
    CVPixelBufferLockBaseAddress(b,[])
    let stride=CVPixelBufferGetBytesPerRow(b)
    let p=CVPixelBufferGetBaseAddress(b)!.assumingMemoryBound(to: UInt8.self)
    for y in 0..<200 {
        for x in 0..<200 {
            let k=y*stride+4*x
            let pink=abs(x-100)<18 && y>=70 && y<90+rows
            p[k]=pink ? 120:104;p[k+1]=pink ? 81:139;p[k+2]=pink ? 209:198;p[k+3]=255
        }
    }
    CVPixelBufferUnlockBaseAddress(b,[])
    return TraiggerTongueEstimate.score(b,left:[50,80],right:[150,80],lip:[100,80],bottom:[100,90],gain:1)
}
print(score(0),score(6),score(11),score(25))
precondition(score(0)==0 && score(6)==0 && score(11)>0 && score(25)==1)
for hz in [15,30] {
    var t=TraiggerTongueEstimate()
    precondition(t.update(1,time:0)==0)
    precondition(t.update(0,time:1/Double(hz))==0)
    var a: Float=0
    for i in 2...hz {a=t.update(1,time:Double(i)/Double(hz))}
    precondition(a>0.98)
    for i in 1...hz {a=t.update(0,time:1+Double(i)/Double(hz))}
    precondition(a<0.01)
}
print("PASS")
SWIFT
swift -module-cache-path "$work/cache" "$work/testTT.swift"
