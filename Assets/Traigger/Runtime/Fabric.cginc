// Coordenadas en reposo de la prenda. La imagen se deforma junto a los vértices.
sampler2D _FabricTex;
float4 _FabricFit;
float3 fabricColor(float3 baseColor,float2 fabricPoint,float shade){
    if(abs(_FabricFit.x)<.001)return baseColor;
    float2 uv=(fabricPoint-_FabricFit.zw*.5)/abs(_FabricFit.xy)+.5;
    float4 ink=tex2D(_FabricTex,uv);
    if(_FabricFit.x>0){
        // Una sola copia. Suavizamos el límite sin alterar la transparencia de la prenda.
        float2 edge=min(uv,1-uv)/max(fwidth(uv),.00001);
        ink*=saturate(min(edge.x,edge.y));
    }
    return baseColor*(1-ink.a)+ink.rgb*shade;
}
