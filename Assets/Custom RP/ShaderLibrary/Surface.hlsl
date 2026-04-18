//存储表面信息用于光照计算
#ifndef CUSTOM_SURFACE_INCLUDED
#define CUSTOM_SURFACE_INCLUDED

struct Surface {
	float3 normal;
	float3 viewDirection;
	float3 color;
	float metallic;
	float smoothness;
	float alpha;
};

#endif