#ifndef CUSTOM_BRDF_INCLUDED
#define CUSTOM_BRDF_INCLUDED
#define MIN_REFLECTIVITY 0.04

float OneMinusReflectivity (float metallic) {//定义了一个最小反射率，因为即使完全非金属也会有高光反射部分
	float range = 1.0 - MIN_REFLECTIVITY;
	return range - metallic * range;
}//注意纯金属没有漫反射，根据金属度确定漫反射的强度

struct BRDF {
	float3 diffuse;
	float3 specular;
	float roughness;
};

BRDF GetBRDF (Surface surface,bool applyAlphaToDiffuse = false) {
	BRDF brdf;
	
	brdf.diffuse = surface.color * OneMinusReflectivity(surface.metallic);
	if(applyAlphaToDiffuse){//是否开启预乘Alpha，要保留高光，注意混合模式改为One OneMinusSrcAlpha
		brdf.diffuse *= surface.alpha;
	}
	brdf.specular = lerp(MIN_REFLECTIVITY,surface.color,surface.metallic);//材质高光色：完全非金属，高光为白色，强度为MIN_REFLECTIVITY；完全金属高光为color色

	float perceptualRoughness = PerceptualSmoothnessToPerceptualRoughness(surface.smoothness);//pr = 1.0 -ps
	brdf.roughness = PerceptualRoughnessToRoughness(perceptualRoughness);//r = pr * pr 从感知的粗糙度到实际粗糙度，让smoothness的调节在感官上均匀变化
	return brdf;
}


float SpecularStrength (Surface surface ,BRDF brdf ,Light light){
	float3 h = SafeNormalize(light.direction + surface.viewDirection);
	float nh2 = Square(saturate(dot(surface.normal, h)));
	float lh2 = Square(saturate(dot(light.direction, h)));
	float r2 = Square(brdf.roughness);
	float d2 = Square(nh2 * (r2 - 1.0) + 1.00001);
	float normalization = brdf.roughness * 4.0 + 2.0;
	return r2 / (d2 * max(0.1, lh2) * normalization);
}
float3 DirectBRDF(Surface surface ,BRDF brdf ,Light light){
	return SpecularStrength(surface,brdf,light) * brdf.specular + brdf.diffuse;
}
#endif