//仅在Editor即编辑器模式下执行的代码


using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

partial class CameraRenderer//分部类，只需写一次省略访问修饰符public
{
    partial void DrawGizmos();

    partial void DrawUnsupportedShaders();//在#if UNITY_EDITOR指令块外声明一个空的分部方法，让编译器能够读取到这个函数来规避报错；当在Editor中运行时，才会接着执行#if UNITY_EDITOR中的函数内容

	partial void PrepareForSceneWindow ();

	partial void PrepareBuffer ();
    
#if UNITY_EDITOR
    static ShaderTagId[] legacyShaderTagIds = {//记录Unity所有默认shader用于查找（在这里已经过时）
		new ShaderTagId("Always"),
		new ShaderTagId("ForwardBase"),
		new ShaderTagId("PrepassBase"),
		new ShaderTagId("Vertex"),
		new ShaderTagId("VertexLMRGBM"),
		new ShaderTagId("VertexLM")
	};

    static Material errorMaterial;

    partial void DrawGizmos () {
		if (Handles.ShouldRenderGizmos()) {
			context.DrawGizmos(camera, GizmoSubset.PreImageEffects);
			context.DrawGizmos(camera, GizmoSubset.PostImageEffects);
		}
	}

    partial void DrawUnsupportedShaders () { //查找不受我们的管线支持的shader
        if (errorMaterial == null) {
			errorMaterial =
			new Material(Shader.Find("Hidden/InternalErrorShader"));//设置material为粉色错误材质
		}
		var drawingSettings = new DrawingSettings(
			legacyShaderTagIds[0], new SortingSettings(camera)
        )
        {
            overrideMaterial = errorMaterial    //把使用不受支持shader的材质更换为粉色错误材质
        };
        for (int i = 1; i < legacyShaderTagIds.Length; i++) { //将legacyShaderTagIds数组中的pass名加入，用于检查是否存在过时pass
			drawingSettings.SetShaderPassName(i, legacyShaderTagIds[i]);
		}
		var filteringSettings = FilteringSettings.defaultValue;
		context.DrawRenderers(
			cullingResults, ref drawingSettings, ref filteringSettings
		);
		
	}

	partial void PrepareForSceneWindow () {
		if (camera.cameraType == CameraType.SceneView) {
			ScriptableRenderContext.EmitWorldGeometryForSceneView(camera);
		}
	}

	string SampleName { get; set; }

	partial void PrepareBuffer () {//在Editor中，让不同相机的渲染在不同的buffer中，使帧调试器结构清晰。相机按照其深度递增的顺序渲染
		Profiler.BeginSample("Editor Only");//让分相机导致的额外的检索步骤单独在名为EditorOnly栏内，让Profier层级清晰易懂
		buffer.name =SampleName= camera.name;//SampleName统一采样和缓冲的名字
		Profiler.EndSample();
	}
#else
	const string SampleName = bufferName;

    
#endif
   
}
