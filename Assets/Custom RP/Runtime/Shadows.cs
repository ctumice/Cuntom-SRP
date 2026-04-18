using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class Shadows {

	const string bufferName = "Shadows";

	CommandBuffer buffer = new CommandBuffer {
		name = bufferName
	};

	ScriptableRenderContext context;

	CullingResults cullingResults;

	ShadowSettings settings;

    int ShadowedDirectionalLightCount;
    
    const int maxShadowedDirectionalLightCount = 1;//能产生阴影的方向光最大数量

    struct ShadowedDirectionalLight {
		public int visibleLightIndex;
	}

	ShadowedDirectionalLight[] ShadowedDirectionalLights =
		new ShadowedDirectionalLight[maxShadowedDirectionalLightCount];//初始化一个元素为结构体ShadowedDirectionalLight的数组

    static int dirShadowAtlasId = Shader.PropertyToID("_DirectionalShadowAtlas");//阴影图Id

	public void Setup (
		ScriptableRenderContext context, CullingResults cullingResults,
		ShadowSettings settings
	) {
		this.context = context;
		this.cullingResults = cullingResults;
		this.settings = settings;
        ShadowedDirectionalLightCount = 0;//初始化阴影方向光计数
	}

    /// <summary>
    /// 为需要投射阴影的方向光源预留空间，并存储其索引。
    /// </summary>
    /// <param name="light"></param>
    /// <param name="visibleLightIndex"></param>
    public void ReserveDirectionalShadows(Light light, int visibleLightIndex)
    {
        if (ShadowedDirectionalLightCount < maxShadowedDirectionalLightCount && 
			light.shadows != LightShadows.None && light.shadowStrength > 0f &&
			cullingResults.GetShadowCasterBounds(visibleLightIndex, out Bounds b))//注意剔除阴影模式为无的光源(参数二)和该光源投射阴影范围内没有物体需要阴影投射（参数三）
        {
            ShadowedDirectionalLights[ShadowedDirectionalLightCount++] =
                new ShadowedDirectionalLight
                {
                    visibleLightIndex = visibleLightIndex
                };
        }
    }

    public void Render () {
		if (ShadowedDirectionalLightCount > 0) {
			RenderDirectionalShadows();
		}
        else {
			buffer.GetTemporaryRT(//没有阴影需要生成时也生成一个阴影RT防止部分版本着色器报错
				dirShadowAtlasId, 1, 1,
				32, FilterMode.Bilinear, RenderTextureFormat.Shadowmap
			);
		}
	}

    /// <summary>
    /// 创建临时RT用于阴影写入
    /// </summary>
	void RenderDirectionalShadows ()
    {
        int atlasSize = (int)settings.directional.atlasSize;
		buffer.GetTemporaryRT(dirShadowAtlasId, atlasSize, atlasSize,32, FilterMode.Bilinear, RenderTextureFormat.Shadowmap);//获取临时RT用于存储阴影纹理，32是深度缓冲区位数
        buffer.SetRenderTarget(//指示GPU将图像渲染到该RT上
			dirShadowAtlasId,
			RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store
		);
        buffer.ClearRenderTarget(true, false, Color.clear);//仅清除深度缓冲区。因为阴影图只用到深度值，RT中是否存在color没有关系
        buffer.BeginSample(bufferName);
		ExecuteBuffer();//执行该buffer，进行获取RT与清理深度值操作。为阴影的写入做准备

        for (int i = 0; i < ShadowedDirectionalLightCount; i++) {
			RenderDirectionalShadows(i, atlasSize);
		}
		
		buffer.EndSample(bufferName);
		ExecuteBuffer();
    }

    /// <summary>
    /// 根据光源和剔除结果设置ShadowDrawingSettings
    /// </summary>
    /// <param name="index"></param>
    /// <param name="tileSize"></param>
    void RenderDirectionalShadows(int index, int tileSize)
    {
        ShadowedDirectionalLight light = ShadowedDirectionalLights[index];
		var shadowSettings =
			new ShadowDrawingSettings(cullingResults, light.visibleLightIndex,BatchCullingProjectionType.Orthographic);
        cullingResults.ComputeDirectionalShadowMatricesAndCullingPrimitives(
			light.visibleLightIndex, 0, 1, Vector3.zero, tileSize, 0f,
			out Matrix4x4 viewMatrix, out Matrix4x4 projectionMatrix,
			out ShadowSplitData splitData
		);//计算阴影的变换矩阵以及和视锥体重合的裁剪空间立方体
        shadowSettings.splitData = splitData;//拷贝输出的data
		buffer.SetViewProjectionMatrices(viewMatrix, projectionMatrix);//应用变换矩阵
        ExecuteBuffer();//执行buffer
		context.DrawShadows(ref shadowSettings);//传递给上下文，调用DrawShadows安排阴影绘制
        //注意DrawShadows仅会渲染"LightMode"="ShadowCaster"的Pass
    }
    
    /// <summary>
    /// 释放储存阴影纹理的临时RT
    /// </summary>
    public void Cleanup () {
		buffer.ReleaseTemporaryRT(dirShadowAtlasId);
		ExecuteBuffer();
	}


    void ExecuteBuffer () {
		context.ExecuteCommandBuffer(buffer);
		buffer.Clear();
	}
}
