using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
//渲染管线Asset

[CreateAssetMenu(menuName = "Rendering/Custom Render Pipeline")]


public class CustomRenderPipelineAsset : RenderPipelineAsset
{
    [SerializeField]
    bool useDynamicBatching = true, useGPUInstancing = true, useSRPBatcher = true;

    protected override RenderPipeline CreatePipeline()//CreatePipeline()是基类RenderPipelineAsset的抽象方法，必须重载才能通过编译
    {
        return new CustomRenderPipeline(useDynamicBatching,useGPUInstancing,useSRPBatcher,shadows);//返回渲染管线新实例
    }

    [SerializeField]
    ShadowSettings shadows = default;//初始化ShadowSettings.cs中的ShadowSettings类=null，而又给类标记[System.Serializable]，让Unity自动给shadows分配空间并保存Inspector的数值
}
