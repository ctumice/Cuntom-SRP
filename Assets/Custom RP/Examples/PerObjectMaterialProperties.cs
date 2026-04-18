//给使用同一材质的不同物体改变Properties属性
//但是挂载该脚本的材质无法被合批，只能各自进行draw call调用
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PerObjectMaterialProperties : MonoBehaviour
{
    static int baseColorId = Shader.PropertyToID("_BaseColor"),
                cutoffId = Shader.PropertyToID("_Cutoff"),
                metallicId = Shader.PropertyToID("_Metallic"),
		        smoothnessId = Shader.PropertyToID("_Smoothness");
    

    [SerializeField]
    Color baseColor  = Color.white;
    [SerializeField,Range(0.0f,1.0f)]
    float cutoff = 0.5f, metallic = 0f, smoothness = 0.5f;
    static MaterialPropertyBlock block;//static表示所有物体共用同一个block，使用这个block来设置material的参数

    void OnValidate()//组件更改时调用（Editor）
    {
        if(block == null)
        {
            block = new MaterialPropertyBlock();
        }
        block.SetColor(baseColorId,baseColor);//将ID和Color存到block中
        block.SetFloat(cutoffId,cutoff);
        block.SetFloat(metallicId,metallic);
        block.SetFloat(smoothnessId,smoothness);
        GetComponent<Renderer>().SetPropertyBlock(block);//传递block数据给渲染器
    }

    void Awake()//让OnValidate()在Builds中也被调用，应用颜色更改
    {
        OnValidate();
    }

}
