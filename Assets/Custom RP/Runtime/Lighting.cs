using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public class Lighting 
{
    const string bufferName = "Lighting";

    CommandBuffer buffer = new CommandBuffer
    {
        name = bufferName
    };


    CullingResults cullingResults;

    Shadows shadows = new Shadows();

    /// <summary>
    /// 设置光照信息并传递给GPU
    /// </summary>
    /// <param name="context"></param>
    public void Setup (ScriptableRenderContext context, CullingResults cullingResults,ShadowSettings shadowSettings) {
        this.cullingResults = cullingResults;
		buffer.BeginSample(bufferName);
        shadows.Setup(context, cullingResults, shadowSettings);
		// SetupDirectionalLight();
        SetupLights();
        shadows.Render();
		buffer.EndSample(bufferName);
		context.ExecuteCommandBuffer(buffer);//使用CommandBuffer调度buffer到GPU（给GPU的指令都需要通过其传递），能够延迟执行，且能够支持SRP Batcher
		buffer.Clear();
	}

    public void Cleanup () {
		shadows.Cleanup();
	}

    const int maxDirLightCount = 4;

	static int//将Shader中的属性用Id替代，把属性传给gpu时直接传id和数据，shader即可得到赋值的属性
        dirLightCountId = Shader.PropertyToID("_DirectionalLightCount"),
		dirLightColorsId = Shader.PropertyToID("_DirectionalLightColors"),
		dirLightDirectionsId = Shader.PropertyToID("_DirectionalLightDirections"),
        dirLightShadowDataId = Shader.PropertyToID("_DirectionalLightShadowData");

    static Vector4[]
		dirLightColors = new Vector4[maxDirLightCount],
		dirLightDirections = new Vector4[maxDirLightCount],
		dirLightShadowData = new Vector4[maxDirLightCount];

	void SetupDirectionalLight (int index,ref VisibleLight visibleLight) {//VisibleLight结构体庞大，应传递引用
        dirLightColors[index] = visibleLight.finalColor;
        dirLightDirections[index] = -visibleLight.localToWorldMatrix.GetColumn(2);//该矩阵的第三列是光的前向向量，需要的是指向光源的方向用于后续计算，故取负号
        dirLightShadowData[index] = shadows.ReserveDirectionalShadows(visibleLight.light, index);//获取方向光信息保存阴影
    }

    /// <summary>
    /// 筛选出剔除结果中的可见光并传入其中的方向光数据到数组中
    /// </summary>
    void SetupLights()
    {
        NativeArray<VisibleLight> visibleLights = cullingResults.visibleLights;
        //NativeArray是一个类似于数组的结构体，但它提供了与原生内存缓冲区的连接。这使得在托管的 C# 代码和 Unity 原生引擎代码之间高效地共享数据成为可能。
        int dirLightCount = 0;
        for (int i = 0; i < visibleLights.Length; i++)//遍历所有可见光
        {
            VisibleLight visibleLight = visibleLights[i];
            if (visibleLight.lightType == LightType.Directional)//忽略除方向光外其他类型的光
            {
                SetupDirectionalLight(dirLightCount++, ref  visibleLight);
                if (dirLightCount >= maxDirLightCount)//考虑性能仅支持maxDirLightCount个方向光输入
                {
                    break;
                }
            }

        }

        //将包含所有光照的整个数组传递给buffer
        buffer.SetGlobalInt(dirLightCountId, dirLightCount);
		buffer.SetGlobalVectorArray(dirLightColorsId, dirLightColors);
		buffer.SetGlobalVectorArray(dirLightDirectionsId, dirLightDirections);
        buffer.SetGlobalVectorArray(dirLightShadowDataId, dirLightShadowData);

    }

}
