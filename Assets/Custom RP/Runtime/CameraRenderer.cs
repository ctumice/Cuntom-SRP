using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class CameraRenderer 
{
    ScriptableRenderContext context;

    Camera camera;

    const string bufferName = "Render Camera";

    CommandBuffer buffer = new CommandBuffer
    {
        name = bufferName
    }; //创建CommandBuffer实例并初始化实例中的name字段

    CullingResults cullingResults;

    static ShaderTagId 
        unlitShaderTagId = new ShaderTagId("SRPDefaultUnlit"),//指明使用Unlit型着色器
        litShaderTagId = new ShaderTagId("CustomLit");

    // static ShaderTagId[] legacyShaderTagIds = {//记录Unity所有默认shader用于查找（在这里已经过时）
	// 	new ShaderTagId("Always"),
	// 	new ShaderTagId("ForwardBase"),
	// 	new ShaderTagId("PrepassBase"),
	// 	new ShaderTagId("Vertex"),
	// 	new ShaderTagId("VertexLMRGBM"),
	// 	new ShaderTagId("VertexLM")
	// };

    // static Material errorMaterial;

    Lighting lighting = new Lighting();

    public void Render (ScriptableRenderContext context,Camera camera,bool useDynamicBatching,bool useGPUInstancing,ShadowSettings shadowSettings)
    {
        this.context = context;
        this.camera = camera;
        PrepareBuffer ();
        PrepareForSceneWindow();
        if (!Cull(shadowSettings.maxDistance))
        {
            return;
        }
        buffer.BeginSample(SampleName);//让帧调试器中Shadows buffer嵌套在Main Camera之下，类似创建子文件夹。保持整洁
		ExecuteBuffer();
        lighting.Setup(context,cullingResults,shadowSettings);//先设置光照、阴影
        buffer.EndSample(SampleName);
        Setup();//设置相机
        DrawVisibleGeometry(useDynamicBatching,useGPUInstancing);//再绘制几何体
        DrawUnsupportedShaders();//绘制已不受支持的unity shader并标记为粉红色
        DrawGizmos();
        lighting.Cleanup();//完成当前帧所有渲染计算后清理shadowsRT
        Submit();
    }

    void Setup()//注意各指令的顺序会影响帧调试器的层级结构和渲染性能
    {
        context.SetupCameraProperties(camera);//应用相机属性到Context，Unity会应用VP矩阵，让场景正确渲染，可随相机视角移动
        CameraClearFlags flags = camera.clearFlags;//获取相机的清除标志，即绘制前如何去覆盖清理画面，枚举类型从1到4分别是 Skybox、Color、Depth和 Nothing 
        buffer.ClearRenderTarget(flags <= CameraClearFlags.Depth , 
                flags <= CameraClearFlags.Color , 
                flags == CameraClearFlags.Color ?  camera.backgroundColor.linear : Color.clear);//根据设置的相机ClearFlag来清除上一帧的渲染数据。前两个代表是否清除深度和颜色，第三个参数代表使用的覆盖颜色(相机背景色)
        //注意ClearRenderTarget要在应用相机属性SetupCameraProperties之后，反之只能调用低效的Draw GL，绘制一个黑色的面片来强行覆盖前面的颜色。
        buffer.BeginSample(SampleName);//注入Profier样本，和EndSample之间执行的渲染会作为定义的bufferName显示在profiler和frame debugger中
        ExecuteBuffer();
        
    }
    void Submit()//Context作为缓冲区，只有提交后渲染才能启动
    {
        buffer.EndSample(SampleName);
        ExecuteBuffer();
        context.Submit();
    }

    void DrawVisibleGeometry(bool useDynamicBatching, bool useGPUInstancing)//绘制相机内几何体
    {
        var sortingSettings = new SortingSettings(camera){
            criteria = SortingCriteria.CommonOpaque};//确定是否应用正交投影与基于距离的排序规则,并设置绘制顺序为不透明物体的从前往后
        var drawingSettings = new DrawingSettings(unlitShaderTagId, sortingSettings)
        {
            enableDynamicBatching = useDynamicBatching,
            enableInstancing = useGPUInstancing
        };//包含着色器信息和对象的排序规则
        drawingSettings.SetShaderPassName(1,litShaderTagId);
        var filteringSettings = new FilteringSettings(RenderQueueRange.opaque);//传入结构体指明允许哪些渲染队列，这里先仅渲染不透明几何体
        context.DrawRenderers(
            cullingResults, ref drawingSettings , ref filteringSettings
        );

        context.DrawSkybox(camera);//调用Context的方法绘制天空盒

        //这里再次调用Settings和DrawRenderers的目的是让透明物体在Skybox渲染后渲染，使渲染队列正确
        sortingSettings.criteria = SortingCriteria.CommonTransparent;//渲染顺序为透明物体，即从后往前渲染
		drawingSettings.sortingSettings = sortingSettings;
		filteringSettings.renderQueueRange = RenderQueueRange.transparent;//更改渲染队列范围为透明物体
		context.DrawRenderers(
			cullingResults, ref drawingSettings, ref filteringSettings
		);
    }

    void ExecuteBuffer()//将之前在CommandBuffer中累积的渲染命令提交给GPU执行，并在执行后清空CommandBuffer以便可以重新开始累积新的渲染指令
    {
        context.ExecuteCommandBuffer(buffer);
        buffer.Clear();
    }

    bool Cull(float maxShadowDistance)
    {
        if(camera.TryGetCullingParameters(out ScriptableCullingParameters p))//尝试获取相机组件的Culling数据，用于检测相机是否可以进行剔除操作
        {
            p.shadowDistance = Mathf.Min(maxShadowDistance,camera.farClipPlane);//阴影距离通过剔除参数ScriptableCullingParameters设置。且注意和远平面取小值来避免渲染超出摄像机视锥体的阴影
            cullingResults = context.Cull(ref p);//传递引用，防止产生结构体副本浪费内存
            return true;
        }
        return false;
    }
    

    // void DrawUnsupportedShaders () { //查找不受我们的管线支持的shader
    //     if (errorMaterial == null) {
	// 		errorMaterial =
	// 		new Material(Shader.Find("Hidden/InternalErrorShader"));//设置material为粉色错误材质
	// 	}
	// 	var drawingSettings = new DrawingSettings(
	// 		legacyShaderTagIds[0], new SortingSettings(camera)
    //     )
    //     {
    //         overrideMaterial = errorMaterial    //把使用不受支持shader的材质更换为粉色错误材质
    //     };
    //     for (int i = 1; i < legacyShaderTagIds.Length; i++) { //将legacyShaderTagIds数组中的pass名加入，用于检查是否存在过时pass
	// 		drawingSettings.SetShaderPassName(i, legacyShaderTagIds[i]);
	// 	}
	// 	var filteringSettings = FilteringSettings.defaultValue;
	// 	context.DrawRenderers(
	// 		cullingResults, ref drawingSettings, ref filteringSettings
	// 	);
	// }

   
}
