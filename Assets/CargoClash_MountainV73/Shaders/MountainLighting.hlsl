#ifndef CARGO_MOUNTAIN_LIGHTING_INCLUDED
#define CARGO_MOUNTAIN_LIGHTING_INCLUDED
InputData MountainLightingInput(float3 world,half3 normal,float4 shadow,float4 clip)
{
    InputData data=(InputData)0;
    data.positionWS=world;data.normalWS=normalize(normal);data.viewDirectionWS=GetWorldSpaceNormalizeViewDir(world);
    data.shadowCoord=shadow;
    #if defined(MAIN_LIGHT_CALCULATE_SHADOWS) && !defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
        data.shadowCoord=TransformWorldToShadowCoord(world);
    #endif
    data.fogCoord=ComputeFogFactor(clip.z);data.bakedGI=SampleSH(data.normalWS);
    data.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(clip);data.shadowMask=half4(1,1,1,1);
    return data;
}
#endif
