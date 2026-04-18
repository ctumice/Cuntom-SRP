using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
//渲染管线实例

public class CustomRenderPipeline : RenderPipeline
{   
    bool useDynamicBatching, useGPUInstancing;
    ShadowSettings shadowSettings;
    public CustomRenderPipeline (
        bool useDynamicBatching,bool useGPUInstancing,bool useSRPBatcher,ShadowSettings shadowSettings
    ) { //构造函数，创建/修改管线实例时根据变量选择开启SRP批处理、动态批处理与GPU实例化
        this.shadowSettings = shadowSettings;
        this.useDynamicBatching = useDynamicBatching;
        this.useGPUInstancing = useGPUInstancing;
		GraphicsSettings.useScriptableRenderPipelineBatching = useSRPBatcher;
        GraphicsSettings.lightsUseLinearIntensity = true;//将光照颜色转到线性空间
	}
    CameraRenderer renderer = new CameraRenderer();

    //重载该方法以创建具体渲染管线
    protected override void Render(ScriptableRenderContext context, Camera[] cameras)
    {
        
    }
    //新的重载方法，相比数组可以动态调整大小往列表增删活动相机，减少GC压力.
    //每一帧都会调用，传递上下文结构体提供引擎连接，以及活动摄像机列表
    protected override void Render(ScriptableRenderContext context, List<Camera> cameras)
    {
        for (int i = 0; i < cameras.Count; i++)//调用CameraRenderer类并渲染相机
        {
            renderer.Render(context,cameras[i],useDynamicBatching,useGPUInstancing,shadowSettings);
        }
    }
}
