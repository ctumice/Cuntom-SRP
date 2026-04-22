#ifndef CUSTOM_LIGHTING_INCLUDED
#define CUSTOM_LIGHTING_INCLUDED



float3 IncomingLight (Surface surface,Light light){
	return saturate(dot(surface.normal,light.direction)) * light.color;
}
float3 GetLighting (Surface surface,BRDF brdf,Light light){//计算光照颜色
	return IncomingLight(surface,light) * DirectBRDF(surface, brdf, light) * light.attenuation;
}

float3 GetLighting (Surface surfaceWS,BRDF brdf) { //没有Light输入时,即需处理多个方向光输入的情形
	ShadowData shadowData = GetShadowData(surfaceWS);
	float3 color = 0.0;
	for (int i = 0; i < GetDirectionalLightCount(); i++) {
		Light light = GetDirectionalLight(i, surfaceWS, shadowData);
		color += GetLighting(surfaceWS, brdf, light);//GetDirectionalLight()在Light.hlsl定义，读取方向光数组的信息
	}
	return color;
}
#endif