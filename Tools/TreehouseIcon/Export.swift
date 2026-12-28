// Desde la raíz del proyecto: swift Tools/TreehouseIcon/Export.swift
// Componer los formatos de distribución conservando el original transparente.
import Foundation
import CoreGraphics
import ImageIO

let root = URL(fileURLWithPath: FileManager.default.currentDirectoryPath)
let folder = root.appendingPathComponent("Assets/Traigger/Editor/Icons")
let source = CGImageSourceCreateWithURL(root.appendingPathComponent("Tools/TreehouseIcon/Traigger.png") as CFURL,nil)!
let head = CGImageSourceCreateImageAtIndex(source,0,nil)!
let rgb = CGColorSpace(name: CGColorSpace.sRGB)!
func export(_ name: String, _ size: Int, _ scale: CGFloat, background: Bool = false, inset: CGFloat = 0, circle: Bool = false) {
    let opaque = background && inset == 0 && !circle
    let ctx = CGContext(data:nil,width:size,height:size,bitsPerComponent:8,bytesPerRow:0,space:rgb,
        bitmapInfo:(opaque ? CGImageAlphaInfo.noneSkipLast : .premultipliedLast).rawValue)!
    ctx.scaleBy(x:CGFloat(size),y:CGFloat(size))
    let box = CGRect(x:0,y:0,width:1,height:1).insetBy(dx:inset,dy:inset)
    if background {
        if circle { ctx.addEllipse(in:box);ctx.clip() }
        else if inset>0 {
            let r = box.width*0.225
            ctx.addPath(CGPath(roundedRect:box,cornerWidth:r,cornerHeight:r,transform:nil))
            ctx.clip()
        }
        // El fondo opaco llega hasta el borde en las plataformas que añaden su propia máscara.
        let colors:[CGFloat] = [0.19,0.93,0.88,1, 0.045,0.57,0.91,1, 0.16,0.23,0.67,1]
        let g=CGGradient(colorSpace:rgb,colorComponents:colors,locations:[0,0.52,1],count:3)!
        ctx.drawLinearGradient(g,start:CGPoint(x:box.minX,y:box.maxY),end:CGPoint(x:box.maxX,y:box.minY),options:[])
    }
    if scale>0 {
        let w=box.width*scale
        ctx.interpolationQuality = .high
        ctx.draw(head,in:CGRect(x:(1-w)/2,y:(1-w)/2,width:w,height:w))
    }
    let file=folder.appendingPathComponent(name+".png")
    let dest=CGImageDestinationCreateWithURL(file as CFURL,"public.png" as CFString,1,nil)!
    CGImageDestinationAddImage(dest,ctx.makeImage()!,nil)
    precondition(CGImageDestinationFinalize(dest))
}
// El lanzador Android amplía el centro del lienzo adaptativo. El visor usa un disco.
export("AppIcon",1024,0.89,background:true)
export("Desktop",1024,0.89,background:true,inset:0.088)
export("Background",1024,0,background:true)
export("VisionFront",1024,0.735)
export("AdaptiveFront",432,0.49)
export("Round",512,0.75,background:true,circle:true)
export("PlayStore",512,0.89,background:true)

// El banner de Android TV es panorámico. Mantener la cara cuadrada en el centro.
for front in [true,false] {
    let c=CGContext(data:nil,width:640,height:360,bitsPerComponent:8,bytesPerRow:0,space:rgb,
        bitmapInfo:(front ? CGImageAlphaInfo.premultipliedLast : .noneSkipLast).rawValue)!
    c.interpolationQuality = .high
    if front { c.draw(head,in:CGRect(x:166,y:26,width:308,height:308)) }
    else {
        let bg=CGImageSourceCreateWithURL(folder.appendingPathComponent("Background.png") as CFURL,nil)!
        c.draw(CGImageSourceCreateImageAtIndex(bg,0,nil)!,in:CGRect(x:0,y:0,width:640,height:360))
    }
    let url=folder.appendingPathComponent(front ? "BannerFront.png" : "BannerBack.png")
    let output=CGImageDestinationCreateWithURL(url as CFURL,"public.png" as CFString,1,nil)!
    CGImageDestinationAddImage(output,c.makeImage()!,nil)
    precondition(CGImageDestinationFinalize(output))
}
