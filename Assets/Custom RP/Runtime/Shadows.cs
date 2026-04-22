using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

public class Shadows {

	const string bufferName = "Shadows";

	CommandBuffer buffer = new CommandBuffer {
		name = bufferName
	};

	ScriptableRenderContext context;

	CullingResults cullingResults;

	//存储shadow相关设置
	ShadowSettings settings;//定义类，内容为null，在后面赋值

    int ShadowedDirectionalLightCount;
    
    const int maxShadowedDirectionalLightCount = 4,maxCascades = 4;//能产生阴影的方向光最大数量

    struct ShadowedDirectionalLight {
		public int visibleLightIndex;
		public float slopeScaleBias;
		public float nearPlaneOffset;//灯光设置中的近平面偏移值
	}

	ShadowedDirectionalLight[] ShadowedDirectionalLights =
		new ShadowedDirectionalLight[maxShadowedDirectionalLightCount];//初始化一个元素为结构体ShadowedDirectionalLight的数组

	//Id是为了方便GPU寻址，为需要传给gpu的每个变量创建独有id
    static int dirShadowAtlasId = Shader.PropertyToID("_DirectionalShadowAtlas"),//阴影图Id
			dirShadowMatricesId = Shader.PropertyToID("_DirectionalShadowMatrices"),
			cascadeCountId = Shader.PropertyToID("_CascadeCount"),//级联数id
			cascadeCullingSpheresId = Shader.PropertyToID("_CascadeCullingSpheres"),//剔除球体id
			cascadeDataId = Shader.PropertyToID("_CascadeData"),//级联id
			shadowAtlasSizeId = Shader.PropertyToID("_ShadowAtlasSize"),
			shadowDistanceFadeId = Shader.PropertyToID("_ShadowDistanceFade");//最大阴影距离和淡出范围id


	static Vector4[] cascadeCullingSpheres = new Vector4[maxCascades],//保存级联剔除球数据（xyz坐标+w半径）
			cascadeData = new Vector4[maxCascades];//存储级联具体数据

	static Matrix4x4[] dirShadowMatrices  = new Matrix4x4[maxShadowedDirectionalLightCount* maxCascades];//存储各阴影图块的阴影变换矩阵用于采样,图块中的每个级联也需要自己的变换矩阵

	//存储阴影过滤模式的着色器变体名（关键字）
	static string[] directionalFilterKeywords = {
		"_DIRECTIONAL_PCF3",
		"_DIRECTIONAL_PCF5",
		"_DIRECTIONAL_PCF7",
	};

	static string[] cascadeBlendKeywords =
	{
		"_CASCADE_BLEND_SOFT",
		"_CASCADE_BLEND_DITHER"
	};

	Matrix4x4 ConvertToAtlasMatrix (Matrix4x4 m, Vector2 offset, int split) {
		if (SystemInfo.usesReversedZBuffer) {//处理不同平台深度翻转问题
			m.m20 = -m.m20;
			m.m21 = -m.m21;
			m.m22 = -m.m22;
			m.m23 = -m.m23;
		}
		float scale = 1f / split;
		//修改vp矩阵，目的是将/w后结果从(-1,1)映射到(0,1)用于存储到深度图中。即(-w,w)映射到(0,w) ：m.m00 = 0.5f * (m.m00 + m.m30);
		//接着应用切分带来的偏移和缩放，即offset和scale
		m.m00 = (0.5f * (m.m00 + m.m30) + offset.x * m.m30) * scale;
		m.m01 = (0.5f * (m.m01 + m.m31) + offset.x * m.m31) * scale;
		m.m02 = (0.5f * (m.m02 + m.m32) + offset.x * m.m32) * scale;
		m.m03 = (0.5f * (m.m03 + m.m33) + offset.x * m.m33) * scale;
		m.m10 = (0.5f * (m.m10 + m.m30) + offset.y * m.m30) * scale;
		m.m11 = (0.5f * (m.m11 + m.m31) + offset.y * m.m31) * scale;
		m.m12 = (0.5f * (m.m12 + m.m32) + offset.y * m.m32) * scale;
		m.m13 = (0.5f * (m.m13 + m.m33) + offset.y * m.m33) * scale;
		m.m20 = 0.5f * (m.m20 + m.m30);
		m.m21 = 0.5f * (m.m21 + m.m31);
		m.m22 = 0.5f * (m.m22 + m.m32);
		m.m23 = 0.5f * (m.m23 + m.m33);
		return m;
	}

	public void Setup (
		ScriptableRenderContext context, CullingResults cullingResults,
		ShadowSettings settings
	) {
		this.context = context;
		this.cullingResults = cullingResults;
		this.settings = settings;//在这里初始化settings类
        ShadowedDirectionalLightCount = 0;//初始化阴影方向光计数
	}

    /// <summary>
    /// 为需要投射阴影的方向光源预留空间，并存储其索引，返回光源的阴影强度和图块偏移计数
    /// </summary>
    /// <param name="light"></param>
    /// <param name="visibleLightIndex"></param>
    public Vector3 ReserveDirectionalShadows(Light light, int visibleLightIndex)
    {
        if (ShadowedDirectionalLightCount < maxShadowedDirectionalLightCount && 
			light.shadows != LightShadows.None && light.shadowStrength > 0f &&
			cullingResults.GetShadowCasterBounds(visibleLightIndex, out Bounds b))//注意剔除阴影模式为无的光源(参数二)和该光源投射阴影范围内没有物体需要阴影投射（参数三）
        {
            ShadowedDirectionalLights[ShadowedDirectionalLightCount] =
                new ShadowedDirectionalLight
                {
                    visibleLightIndex = visibleLightIndex,
					slopeScaleBias = light.shadowBias,//获取灯光组件的阴影深度偏移值
					nearPlaneOffset = light.shadowNearPlane//获取灯光组件的近平面偏移值
                };
			return new Vector3(light.shadowStrength, settings.directional.cascadeCount *ShadowedDirectionalLightCount++,
			light.shadowNormalBias);
        }
		return Vector3.zero;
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
		int tiles = ShadowedDirectionalLightCount * settings.directional.cascadeCount;
		int split = tiles <= 1 ? 1 : tiles <= 4 ? 2 : 4;//根据tiles数将RT分为1/4/16份
		int tileSize = atlasSize / split;//若光源数多于一个（不多于四个），则需将RT分为四块分别写不同光的阴影图

        for (int i = 0; i < ShadowedDirectionalLightCount; i++) {
			RenderDirectionalShadows(i, split, tileSize);
		}
		buffer.SetGlobalInt(cascadeCountId, settings.directional.cascadeCount);//发送级联计数
		buffer.SetGlobalVectorArray(
			cascadeCullingSpheresId, cascadeCullingSpheres
		);//发送剔除球体信息
		buffer.SetGlobalVectorArray(cascadeDataId, cascadeData);//发送级联信息
		buffer.SetGlobalMatrixArray(dirShadowMatricesId,dirShadowMatrices);//发送各图块的阴影变换矩阵给gpu
		float f = 1f - settings.directional.cascadeFade;
		// buffer.SetGlobalFloat(shadowDistanceId, settings.maxDistance);
		buffer.SetGlobalVector(
			shadowDistanceFadeId,
			new Vector4(1f / settings.maxDistance, 1f / settings.distanceFade,1f / (1f - f * f))
		);//将最大阴影距离和淡出范围作为一组传入，在cpu中提前进行除法计算
		SetKeywords(directionalFilterKeywords, (int)settings.directional.filter - 1);
		SetKeywords(cascadeBlendKeywords,(int)settings.directional.cascadeBlend - 1);
		buffer.SetGlobalVector(
			shadowAtlasSizeId, new Vector4(atlasSize, 1f / atlasSize)
		);//传图块尺寸和纹素尺寸给shader
		buffer.EndSample(bufferName);
		ExecuteBuffer();
    }

	/// <summary>
	/// 根据光源和剔除结果设置ShadowDrawingSettings
	/// </summary>
	/// <param name="index"></param>
	/// <param name="tileSize"></param>
	void RenderDirectionalShadows(int index, int split, int tileSize)
	{
		ShadowedDirectionalLight light = ShadowedDirectionalLights[index];
		var shadowSettings =
			new ShadowDrawingSettings(cullingResults, light.visibleLightIndex, BatchCullingProjectionType.Orthographic);
		int cascadeCount = settings.directional.cascadeCount;//级联数目
		int tileOffset = index * cascadeCount;
		Vector3 ratios = settings.directional.CascadeRatios;//级联比例，即每级阴影的覆盖范围，一般来说应递增
		float cullingFactor =
			Mathf.Max(0f, 0.8f - settings.directional.cascadeFade);//保证淡入淡出范围内的物体不会被剔除；若只设置为1，当级联Fade值较大时，淡入淡出范围会被剔除而产生阴影闪烁
		for (int i = 0; i < cascadeCount; i++)
		{//i为级联索引
			cullingResults.ComputeDirectionalShadowMatricesAndCullingPrimitives(
				light.visibleLightIndex, i, cascadeCount, ratios, tileSize, light.nearPlaneOffset,
				out Matrix4x4 viewMatrix, out Matrix4x4 projectionMatrix,
				out ShadowSplitData splitData
			);//计算阴影的变换矩阵以及和视锥体重合的裁剪空间立方体。阴影图以正交投影渲染
			splitData.shadowCascadeBlendCullingFactor = cullingFactor;//设置级联剔除，在大级联中剔除会被小级联覆盖的物体
			shadowSettings.splitData = splitData;//拷贝输出的data
												 // SetTileViewport(index ,split, tileSize);
			if (index == 0)//只需用第一个光源的splitData数据给级联剔除球分别赋值。因为剔除球只和摄像机位置有关，和光源位置无关
			{
				SetCascadeData(i, splitData.cullingSphere, tileSize);	
			}
			int tileIndex = tileOffset + i;
			dirShadowMatrices[tileIndex] = ConvertToAtlasMatrix(
				projectionMatrix * viewMatrix,
				SetTileViewport(tileIndex, split, tileSize), split
			);
			buffer.SetViewProjectionMatrices(viewMatrix, projectionMatrix);//应用变换矩阵
			buffer.SetGlobalDepthBias(0f, light.slopeScaleBias);
			ExecuteBuffer();//执行buffer
			context.DrawShadows(ref shadowSettings);//传递给上下文，调用DrawShadows安排阴影绘制
													//注意DrawShadows仅会渲染"LightMode"="ShadowCaster"的Pass
			buffer.SetGlobalDepthBias(0f, 0f);
		}
	}

	void SetCascadeData(int index, Vector4 cullingSphere,float tileSize)
	{
		float texelSize = 2f * cullingSphere.w / tileSize;//世界空间纹素大小，剔除球直径/图块大小，即深度图一个像素在世界空间的大小。因为一个图块大小分配为该剔除球包含的空间。用于消除伪影的偏移表面
		float filterSize = texelSize * ((float)settings.directional.filter + 1f);//根据过滤模式增大偏移量来避免伪影出现
		cullingSphere.w -= filterSize;//避免超出剔除范围采样
		cullingSphere.w *=cullingSphere.w;//提前计算好球体半径的平方，方便gpu比较片元位置在哪个球体内
		cascadeCullingSpheres[index] = cullingSphere;//传给存储剔除球信息的数组，然后传给gpu
		cascadeData[index] = new Vector4(1f / cullingSphere.w,filterSize* 1.4142136f);//传递剔除球半径的倒数 偏移纹素大小（对角线长度）

	}

	/// <summary>
	/// 设置索引为index的阴影图的渲染区域。split为切分数，tileSize为一块图的大小
	/// </summary>
	/// <param name="index"></param>
	/// <param name="split"></param>
	/// <param name="tileSize"></param>
	Vector2 SetTileViewport (int index, int split ,float tileSize)
	{
		Vector2 offset = new Vector2(index % split,index / split);
		buffer.SetViewport(new Rect(offset.x * tileSize,offset.y * tileSize, tileSize, tileSize));
		return offset;
	}
	/// <summary>
	/// 启用对应的关键字，调整过滤方式和级联混合模式
	/// </summary>
	/// <param name="keywords"></param>
	/// <param name="enabledIndex"></param>
	void SetKeywords(string[] keywords , int enabledIndex)
	{
		//读取URP Assets中用户设置的过滤模式/级联混合模式
		for (int i = 0; i < keywords.Length; i++) {//仅启用设置的关键字，用于仅启用该着色器变体
			if (i == enabledIndex) {
				buffer.EnableShaderKeyword(keywords[i]);
			}
			else {
				buffer.DisableShaderKeyword(keywords[i]);
			}
		}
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
