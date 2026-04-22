//创建着色类型按钮预设(Opaque/Clipping/Fade/Transparent)

using System.Collections;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;



public class CustomShaderGUI : ShaderGUI
{
    MaterialEditor editor;
    Object[] materials;
    MaterialProperty[] properties;
    public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)//继承抽象类重写基类方法OnGUI
    {
        base.OnGUI(materialEditor, properties);
        editor = materialEditor;
        materials = materialEditor.targets;//targets是Editor的通用属性
        this.properties = properties;
        OpaquePreset();
		ClipPreset();
		FadePreset();
		TransparentPreset();
    }
    bool SetProperty(string name,float value)
    {
        MaterialProperty property = FindProperty(name, properties, false);//调用基类函数获取对应的MaterialProperty,第三个参数代表若找不到该属性，则返回null而不是报错
		if (property != null) {
			property.floatValue = value;
			return true;
		}
		return false;
    }
    //设置Properties中普通的属性
    void SetKeyword (string keyword, bool enabled) {
		if (enabled) {
			foreach (Material m in materials) {
				m.EnableKeyword(keyword);
			}
		}
		else {
			foreach (Material m in materials) {
				m.DisableKeyword(keyword);
			}
		}
	}
    void SetProperty(string name,string keyword , bool value)//设置Properties中有关键字的属性
    {
        if(SetProperty(name, value ? 1f : 0f))
        {
            SetKeyword(keyword, value);
        }
		
    }
    bool Clipping {
		set => SetProperty("_Clipping", "_CLIPPING", value);//在赋值Clipping时就将其作为value传入，而不用定义一个SetClipping(bool value)函数传参
	}

	bool PremultiplyAlpha {
		set => SetProperty("_PremultiplyAlpha", "_PREMULTIPLY_ALPHA", value);
	}

	BlendMode SrcBlend {
		set => SetProperty("_SrcBlend", (float)value);
	}

	BlendMode DstBlend {
		set => SetProperty("_DstBlend", (float)value);
	}

	bool ZWrite {
		set => SetProperty("_ZWrite", value ? 1f : 0f);
	}
    RenderQueue RenderQueue {
		set {//同理，定义RenderQueue时使用set直接将其值作为value
			foreach (Material m in materials) {
				m.renderQueue = (int)value;
			}
		}
	}

    bool PresetButton (string name) {
		if (GUILayout.Button(name)) {
			editor.RegisterPropertyChangeUndo(name);
			return true;
		}
		return false;
	}

    void OpaquePreset () {
		if (PresetButton("Opaque")) {
			Clipping = false;
			PremultiplyAlpha = false;
			SrcBlend = BlendMode.One;
			DstBlend = BlendMode.Zero;
			ZWrite = true;
			RenderQueue = RenderQueue.Geometry;
		}
	}
    void ClipPreset()
    {
        if (PresetButton("Clip"))
        {
            Clipping = true;
            PremultiplyAlpha = false;
            SrcBlend = BlendMode.One;
            DstBlend = BlendMode.Zero;
            ZWrite = true;
            RenderQueue = RenderQueue.AlphaTest;
        }
    }
    /// <summary>
    /// 普通的半透明
    /// </summary>
    void FadePreset () {
		if (PresetButton("Fade")) {
			Clipping = false;
			PremultiplyAlpha = false;
			SrcBlend = BlendMode.SrcAlpha;
			DstBlend = BlendMode.OneMinusSrcAlpha;
			ZWrite = false;
			RenderQueue = RenderQueue.Transparent;
		}
	}
    /// <summary>
    /// 使用预乘Alpha，适用于光照正确的半透明表面
    /// </summary>
    void TransparentPreset () { 
		if (HasPremultiplyAlpha && PresetButton("Transparent")) {//若HasPremultiplyAlpha==false，则不会执行后面的创建按钮函数，即隐藏此按钮
			Clipping = false;
			PremultiplyAlpha = true;
			SrcBlend = BlendMode.One;
			DstBlend = BlendMode.OneMinusSrcAlpha;
			ZWrite = false;
			RenderQueue = RenderQueue.Transparent;
		}
	}

    //检查是否存在某属性
    bool HasProperty (string name) =>
		FindProperty(name, properties, false) != null;
    //检查是否存在_PremultiplyAlpha属性（针对Unlit）
    bool HasPremultiplyAlpha => HasProperty("_PremultiplyAlpha");


	//阴影模式设置
	enum ShadowMode {
		On, Clip, Dither, Off
	}

	ShadowMode Shadows {
		set {//创建选项并启用相应变体
			if (SetProperty("_Shadows", (float)value)) {
				SetKeyword("_SHADOWS_CLIP", value == ShadowMode.Clip);
				SetKeyword("_SHADOWS_DITHER", value == ShadowMode.Dither);
			}
		}
	}
}
