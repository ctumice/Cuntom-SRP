Shader "Custom RP/Lit"{
    Properties{
        _BaseMap("BaseMap",2D) = "white"{}
        _BaseColor("Color",Color) = (1.0,1.0,1.0,1.0)
        _Metallic("Metallic",Range(0,1)) = 0
        _Smoothness("Smoothness",Range(0,1)) = 0.5
        [Toggle(_PREMULTIPLY_ALPHA)]_PremultiplyAlpha("PremultiplyAlpha",Float) = 0
        _Cutoff("Alpha Cutoff",Range(0.0,1.0)) = 0.5
        [Enum(UnityEngine.Rendering.BlendMode)]_SrcBlend ("SrcBlend",Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)]_DstBlend ("DstBlend",Float) = 0
        [Enum(Off,0,On,1)] _ZWrite("ZWrite",Float) = 1
        [Toggle(_CLIPPING)]_Clipping ("Alpha Clipping",Float) = 0
        [KeywordEnum(On, Clip, Dither, Off)] _Shadows ("Shadows", Float) = 0
    }
    SubShader{
        Pass{
            Tags{"LightMode" = "CustomLit"}
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            HLSLPROGRAM
            #pragma target 3.5 
            #pragma shader_feature _CLIPPING //根据需要生成_CLIPPING==1/0的着色器变体。使用#if defined(_CLIPPING)写==1的变体添加的shader语句
            #pragma shader_feature _PREMULTIPLY_ALPHA
            //根据关键字启用对应的过滤模式shader变体
            #pragma multi_compile _ _DIRECTIONAL_PCF3 _DIRECTIONAL_PCF5 _DIRECTIONAL_PCF7
            //根据关键字启用对应的级联混合模式shader变体
            #pragma multi_compile _ _CASCADE_BLEND_SOFT _CASCADE_BLEND_DITHER
            #pragma multi_compile_instancing//面板提供GPU实例化选项，生成支持和不支持实例化的变体
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment
            #include "LitPass.hlsl"//shader内核

            ENDHLSL
        }

        Pass{
            Tags { "LightMode" = "ShadowCaster"}
            ColorMask 0
            
            HLSLPROGRAM

            #pragma target 3.5
            #pragma shader_feature _ _SHADOWS_CLIP _SHADOWS_DITHER  //根据阴影模式创建变体
            #pragma multi_compile_instancing
            #pragma vertex ShadowCasterPassVertex
			#pragma fragment ShadowCasterPassFragment
			#include "ShadowCasterPass.hlsl"
            ENDHLSL
        }
    }
    CustomEditor "CustomShaderGUI"

}