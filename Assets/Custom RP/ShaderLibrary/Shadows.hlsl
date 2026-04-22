#ifndef CUSTOM_SHADOWS_INCLUDED
#define CUSTOM_SHADOWS_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Shadow/ShadowSamplingTent.hlsl"
//使用这个库中的过滤函数

#if defined(_DIRECTIONAL_PCF3)
	#define DIRECTIONAL_FILTER_SAMPLES 4 //提供的过滤样本数
	#define DIRECTIONAL_FILTER_SETUP SampleShadow_ComputeSamples_Tent_3x3
#elif defined(_DIRECTIONAL_PCF5)
	#define DIRECTIONAL_FILTER_SAMPLES 9
	#define DIRECTIONAL_FILTER_SETUP SampleShadow_ComputeSamples_Tent_5x5
#elif defined(_DIRECTIONAL_PCF7)
	#define DIRECTIONAL_FILTER_SAMPLES 16
	#define DIRECTIONAL_FILTER_SETUP SampleShadow_ComputeSamples_Tent_7x7
#endif


#define MAX_SHADOWED_DIRECTIONAL_LIGHT_COUNT 4
#define MAX_CASCADE_COUNT 4

TEXTURE2D_SHADOW(_DirectionalShadowAtlas);
#define SHADOW_SAMPLER sampler_linear_clamp_compare
SAMPLER_CMP(SHADOW_SAMPLER);//不使用常规的采样方式（线性滤波）采样深度数据，而自定义一个采样器宏

CBUFFER_START(_CustomShadows)
	int _CascadeCount;
	float4 _CascadeCullingSpheres[MAX_CASCADE_COUNT];
	float4 _CascadeData[MAX_CASCADE_COUNT];
	float4x4 _DirectionalShadowMatrices[MAX_SHADOWED_DIRECTIONAL_LIGHT_COUNT * MAX_CASCADE_COUNT];
	float4 _ShadowAtlasSize;
	float4 _ShadowDistanceFade;
CBUFFER_END


struct DirectionalShadowData{
    float strength;
    int tileIndex;
	float normalBias;//每个光源的法线偏差调节值
};

struct ShadowData {
	int cascadeIndex;
	float cascadeBlend;
	float strength;
};

//根据公式(1-d/m)/f计算边缘淡出效果。函数参数scale和fade以倒数输入（避免在gpu进行除法计算）
float FadedShadowStrength (float distance, float scale, float fade){
	return saturate((1 - distance * scale) * fade);
}

//返回阴影数据，确定使用的级联索引和级联混合系数
ShadowData GetShadowData (Surface surfaceWS) {
	ShadowData data;
	data.cascadeBlend = 1.0;
	//data.strength = surfaceWS.depth < _ShadowDistance ? 1.0 : 0.0;//基本比较语句，下面增加了边缘渐隐淡出的效果(距离淡出)
	data.strength = FadedShadowStrength(
		surfaceWS.depth, _ShadowDistanceFade.x, _ShadowDistanceFade.y
	);//避免下面剔除球判断的误差引起最大距离边缘的物体阴影闪烁，使用片元深度和设置的最大阴影距离提前比较
	int i;
	for (i = 0; i < _CascadeCount; i++) { //遍历级联剔除球（从小到大），直至找到将surfaceWS包含在内的球体
		float4 sphere = _CascadeCullingSpheres[i];
		float distanceSqr = DistanceSquared(surfaceWS.position, sphere.xyz);
		if (distanceSqr < sphere.w) {//w分量存储球体半径
			float fade = FadedShadowStrength(
				distanceSqr, _CascadeData[i].x, _ShadowDistanceFade.z
			);		//为每个级联都计算淡入淡出因子
			if (i == _CascadeCount - 1) {//判断是否处于最后一个级联
				data.strength *= fade;//级联淡出（圆形淡出），和距离淡出共同作用
			}
			else{//如果是其他级联，将fade用于级联间的混合系数
				data.cascadeBlend = fade;
			}
			break;
		}
	}

	if (i == _CascadeCount) { //当i遍历完了球体(没有break时)，说明片元在最大的剔除球之外，即在最大阴影距离之外，不应该出现阴影
		data.strength = 0.0;
	}
	#if defined(_CASCADE_BLEND_DITHER)
		else if(data.cascadeBlend < surfaceWS.dither){//若混合值小于抖动值，则跳转到下一个级联，其效果和_CASCADE_BLEND_SOFT类似，但大大减少了计算量
			i +=1;
		}
	#endif
	#if !defined(_CASCADE_BLEND_SOFT)
		data.cascadeBlend = 1.0;
	#endif
	data.cascadeIndex = i;//由此确定该片元使用的级联索引
	return data;
}

//采样阴影
float SampleDirectionalShadowAtlas (float3 positionSTS) {
	return SAMPLE_TEXTURE2D_SHADOW(
		_DirectionalShadowAtlas, SHADOW_SAMPLER, positionSTS
	);
}

float FilterDirectionalShadow (float3 positionSTS) {
	#if defined(DIRECTIONAL_FILTER_SETUP)//若启用滤波，需要多次采样
		float weights[DIRECTIONAL_FILTER_SAMPLES];
		float2 positions[DIRECTIONAL_FILTER_SAMPLES];
		float4 size = _ShadowAtlasSize.yyxx;//前两个分量分别代表 X 和 Y 方向的纹素尺寸，Z 和 W 方向代表纹理的总尺寸
		DIRECTIONAL_FILTER_SETUP(size, positionSTS.xy, weights, positions);
		float shadow = 0;
		for (int i = 0; i < DIRECTIONAL_FILTER_SAMPLES; i++) {
			shadow += weights[i] * SampleDirectionalShadowAtlas(
				float3(positions[i].xy, positionSTS.z)
			);
		}
		return shadow;
	#else //未启用，则采样一次即可
		return SampleDirectionalShadowAtlas(positionSTS);
	#endif
}

//采样阴影图，得到阴影衰减值attenuation(完全有阴影=0,完全无阴影=1))
float GetDirectionalShadowAttenuation (DirectionalShadowData directional,ShadowData global, Surface surfaceWS) {
    if (directional.strength <= 0.0) {//对于无阴影光源不需要采样阴影
		return 1.0;
	}
	float3 normalBias = surfaceWS.normal * (_CascadeData[global.cascadeIndex].y * directional.normalBias) ;//法线*深度图中一个像素大小得到偏移值_CascadeData[global.cascadeIndex].y，用于偏移物体表面来消除伪影.使用directional.normalBias控制偏移程度，1应为默认值
	float3 positionSTS = mul(
		_DirectionalShadowMatrices[directional.tileIndex],
		float4(surfaceWS.position + normalBias, 1.0)//加上偏移值
	).xyz;//计算深度空间pos
	float shadow = FilterDirectionalShadow(positionSTS);//采样阴影（进行了PCF滤波）
	if (global.cascadeBlend < 1.0) { //如果级联Blend值小于1，说明处于级联过渡区域，需采样下一个级联的shadow并进行插值
		normalBias = surfaceWS.normal *
			(directional.normalBias * _CascadeData[global.cascadeIndex + 1].y);
		positionSTS = mul(
			_DirectionalShadowMatrices[directional.tileIndex + 1],
			float4(surfaceWS.position + normalBias, 1.0)
		).xyz;
		shadow = lerp(
			FilterDirectionalShadow(positionSTS), shadow, global.cascadeBlend
		);
	}
	return lerp(1.0,shadow,directional.strength);//灯光的阴影强度可以影响阴影，当强度为0时衰减值完全不受阴影shadow影响
}

#endif