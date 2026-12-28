#!/bin/bash
# Desde la raíz del proyecto. Genera el icono del panel de Mac y el archivo multirresolución de Windows.
set -eu
src=Assets/Traigger/Editor/Icons/Desktop.png
out=Tools/TreehouseIcon
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
setdir="$tmp/Treehouse.iconset"
mkdir "$setdir"
for side in 16 32 128 256 512; do
    sips -Z "$side" "$src" --out "$setdir/icon_${side}x${side}.png" >/dev/null
    sips -Z "$((side*2))" "$src" --out "$setdir/icon_${side}x${side}@2x.png" >/dev/null
done
# Cada bloque ICNS contiene su código, longitud y los datos PNG originales.
ruby - "$setdir" "$out/Treehouse.icns" <<'RUBY'
dir,dest=ARGV
data=''.b
%w[icp4 icp5 ic07 ic08 ic09 ic11 ic12 ic13 ic14 ic10].each_with_index do |tag,i|
  n=[16,32,128,256,512][i%5]
  png=File.binread("#{dir}/icon_#{n}x#{n}#{i>=5 ? '@2x' : ''}.png")
  data << tag << [png.size+8].pack('N') << png
end
File.binwrite(dest,'icns'+[data.size+8].pack('N')+data)
RUBY
for side in 16 24 32 48 64 128 256; do
    sips -Z "$side" "$src" --out "$tmp/$side.png" >/dev/null
done
# El índice ICO apunta a una imagen PNG por tamaño. El valor cero representa 256 px.
ruby - "$tmp" "$out/Treehouse.ico" <<'RUBY'
dir, dest = ARGV
sizes = [16,24,32,48,64,128,256]
header = [0,1,sizes.size].pack('v3')
body = ''.b
sizes.each do |side|
  data = File.binread("#{dir}/#{side}.png")
  header << [side%256,side%256,0,0,1,32,data.size,6+16*sizes.size+body.size].pack('C4v2V2')
  body << data
end
File.binwrite(dest,header+body)
RUBY
