#ifndef CUSTOM_LIGHT_INCLUDED
#define CUSTOM_LIGHT_INCLUDED

#define MAX_DIRECTIONAL_LIGHT_COUNT 4 //允许参与计算的方向光最大数目。请注意和Lighting.cs中设置的最大值保持相同

CBUFFER_START(_CustomLight) //获取传入CommandBuffer中的光照信息
	int _DirectionalLightCount;
	float4 _DirectionalLightColors[MAX_DIRECTIONAL_LIGHT_COUNT];
	float4 _DirectionalLightDirections[MAX_DIRECTIONAL_LIGHT_COUNT];
	float4 _DirectionalLightShadowData[MAX_DIRECTIONAL_LIGHT_COUNT];
CBUFFER_END

struct Light {
	float3 color;
	float3 direction;
	float attenuation;
};

int GetDirectionalLightCount(){
	return _DirectionalLightCount;
}

DirectionalShadowData GetDirectionalShadowData (int lightIndex,ShadowData shadowData) {
	DirectionalShadowData data;
	data.strength = _DirectionalLightShadowData[lightIndex].x* shadowData.strength;//shadowData.strength仅为1/0，控制阴影有无
	data.tileIndex = _DirectionalLightShadowData[lightIndex].y + shadowData.cascadeIndex;//相加灯光索引和级联索引得到对应的图块索引
	data.normalBias = _DirectionalLightShadowData[lightIndex].z;//控制法线偏移值，默认应为1
	return data;
}

Light GetDirectionalLight (int index, Surface surfaceWS, ShadowData shadowData) {
	Light light;
	light.color = _DirectionalLightColors[index].rgb;
	light.direction = _DirectionalLightDirections[index].xyz;
	DirectionalShadowData dirShadowData = GetDirectionalShadowData(index,shadowData);
	light.attenuation = GetDirectionalShadowAttenuation(dirShadowData, shadowData , surfaceWS);//根据data（阴影强度、采样图块索引）和片元世界坐标采样获取阴影衰减值。注意输入世界空间的表面信息（positionWS）
	// light.attenuation = shadowData.cascadeIndex * 0.25;//测试级联效果
	return light;
}



#endif