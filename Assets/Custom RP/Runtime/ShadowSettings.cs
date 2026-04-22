//阴影的全局设置，这些设置可在SRP Assets中调整
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class ShadowSettings 
{
    [Min(0.001f)]
    public float maxDistance = 100f;

    [Range(0.001f,1f)]
    public float distanceFade = 0.1f;//阴影淡出范围

    //创建枚举存放贴图大小
    public enum MapSize
    {
        _256 = 256,_512 = 512,_1024 = 1024 ,_2048 = 2048,_4096 = 4096,_8192 = 8192
    }

    public enum FilterMode
    {
        PCF2X2,PCF3X3,PCF5X5,PCF7X7
    }

    
    

    [System.Serializable]
    public struct Directional
    {
        public MapSize atlasSize;
        public FilterMode filter;

        [Range(1, 4)]
		public int cascadeCount;

		[Range(0f, 1f)]//级联比例
		public float cascadeRatio1, cascadeRatio2, cascadeRatio3;

        public Vector3 CascadeRatios =>
			new Vector3(cascadeRatio1, cascadeRatio2, cascadeRatio3);//=无法引用非静态字段，需要用get方法，=>为缩略写法
        [Range(0.001f,1f)]
        public float cascadeFade;

        public enum CascadeBlendMode
        {
            Hard,Soft,Dither
        }
        public CascadeBlendMode cascadeBlend;
    }

    

    //初始化赋值
    public Directional directional = new Directional
    {
        atlasSize = MapSize._1024,
        filter = FilterMode.PCF2X2,
        cascadeCount = 4,
		cascadeRatio1 = 0.1f,
		cascadeRatio2 = 0.25f,
		cascadeRatio3 = 0.5f,
        cascadeFade = 0.1f,
        cascadeBlend = Directional.CascadeBlendMode.Hard
    };
}
