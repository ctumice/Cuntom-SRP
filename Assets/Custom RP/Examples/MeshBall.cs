using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

public class MeshBall : MonoBehaviour
{
    static int 
            baseColorId = Shader.PropertyToID("_BaseColor"),
            metallicId = Shader.PropertyToID("_Metallic"),
            smoothnessId = Shader.PropertyToID("_Smoothness");

    [SerializeField]
    Mesh mesh = default;

    [SerializeField]
    Material material = default;

    Matrix4x4[] matrices = new Matrix4x4[1023];
    Vector4[] baseColors = new Vector4[1023];

    float[]
        metallic = new float[1023],
        smoothness = new float[1023];

    MaterialPropertyBlock block;

    void Awake()
    {
        for (int i = 0; i < matrices.Length;i++)
        {
            matrices[i] = Matrix4x4.TRS(
                Random.insideUnitSphere * 10f,Quaternion.Euler(
					Random.value * 360f, Random.value * 360f, Random.value * 360f
				),Vector3.one * Random.Range(0.5f, 1.5f)
            ); //创建一个随机平移、旋转、缩放的变换矩阵
            baseColors[i] = new Vector4(Random.value,Random.value,Random.value,Random.Range(0.5f, 1f));//创建随机颜色
        }
    }
    void Update()
    {
        if(block == null)
        {
            block = new MaterialPropertyBlock();
            block.SetVectorArray(baseColorId,baseColors);//给block赋值ID和对应Color，作为绘制网格实例的参数之一
            //block也可保证网格在热重载后有效
            block.SetFloatArray(metallicId,metallic);
            block.SetFloatArray(smoothnessId,smoothness);
        }
        Graphics.DrawMeshInstanced(mesh,0,material,matrices,1023,block);
    }

}
