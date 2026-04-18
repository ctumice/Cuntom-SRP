//在这里储存各着色器的统一代码

#ifndef CUSTOM_UNLIT_PASS_INCLUDED //重要！保证下面的代码块只被include一次，不会因多次include而被重复复制产生报错
#define CUSTOM_UNLIT_PASS_INCLUDED  //声明已被include，之后被include时将不通过上一行的条件语句

#include "../ShaderLibrary/Common.hlsl"

//shader资源，在全局作用域中声明
TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);
//CBUFFER_START(UnityPerMaterial)//创建CBuffer存储多个物体信息供合批使用
//	float4 _BaseColor;
//CBUFFER_END

//使用下方的宏可以让Unity同时支持SRP Batcher和GPU Instancing，Unity会根据实际情况来启用某一项(若要指定启用GPU Instancing，则需全局关闭SRP Batcher或让物体不支持SRP Batcher)
UNITY_INSTANCING_BUFFER_START(UnityPerMaterial)//生成一个名为UnityPerMaterial的缓冲区，内部的属性可以针对每个实例进行设置
    UNITY_DEFINE_INSTANCED_PROP(float4, _BaseMap_ST)
	UNITY_DEFINE_INSTANCED_PROP(float4, _BaseColor)//float4 _BaseColor;
    UNITY_DEFINE_INSTANCED_PROP(float,_Cutoff)
UNITY_INSTANCING_BUFFER_END(UnityPerMaterial)

struct Attributes{
    float3 positionOS : POSITION;
    float2 baseUV :TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID  //启用GPU Instancing时，将实例索引ID也作为顶点信息
};
struct Varyings{
    float4 positionCS:SV_POSITION;
    float2 baseUV :VAR_BASE_UV;//没有特殊语义
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

Varyings UnlitPassVertex(Attributes input){
    Varyings output;
    UNITY_SETUP_INSTANCE_ID(input);//提取实例索引，支持GPU实例化正常工作
    UNITY_TRANSFER_INSTANCE_ID(input, output);//复制实例的索引ID
    float3 positionWS = TransformObjectToWorld(input.positionOS);
    output.positionCS = TransformWorldToHClip(positionWS);
    float4 baseST = UNITY_ACCESS_INSTANCED_PROP(UnityPerMaterial, _BaseMap_ST);
    output.baseUV = input.baseUV * baseST.xy + baseST.zw;
    return output;
}

float4 UnlitPassFragment(Varyings input):SV_TARGET{
    UNITY_SETUP_INSTANCE_ID(input);
    float4 baseMap = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.baseUV);
    float4 baseColor = UNITY_ACCESS_INSTANCED_PROP(UnityPerMaterial, _BaseColor);//宏访问实例化属性，即可获取任一实例物体的_BaseColor
    float4 base = baseMap * baseColor;

    #if defined(_CLIPPING)
    clip(base.a - UNITY_ACCESS_INSTANCED_PROP(UnityPerMaterial,_Cutoff));
    #endif

    return base;
}

#endif
