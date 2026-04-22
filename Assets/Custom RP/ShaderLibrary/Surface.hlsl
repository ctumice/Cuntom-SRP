//存储表面信息用于光照计算
#ifndef CUSTOM_SURFACE_INCLUDED
#define CUSTOM_SURFACE_INCLUDED

struct Surface {
	float3 position;
	float3 normal;
	float3 viewDirection;
	float depth;
	float3 color;
	float metallic;
	float smoothness;
	float alpha;
	float dither;
};

#endif