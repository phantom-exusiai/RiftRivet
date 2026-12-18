#ifndef RIFTRIVET_STELLAR_NOISE
#define RIFTRIVET_STELLAR_NOISE
float4 stellarHash(float4 x)
{
    x=frac(x*.1031);
    x*=x+33.33;
    return frac(x*(x+x));
}
float gasNoise(float3 p)
{
    float3 q=floor(p), f=frac(p);
    f=f*f*(3-2*f);
    float4 n=dot(q,float3(1,57,113))+float4(0,1,57,58);
    float4 v=lerp(stellarHash(n),stellarHash(n+113),f.z);
    return lerp(lerp(v.x,v.y,f.x),lerp(v.z,v.w,f.x),f.y);
}
float clouds(float3 p)
{
    float a=gasNoise(p);
    p=p.yzx*2.11+float3(3,8,1);
    float b=gasNoise(p);
    return .53*a+.27*b+.14*gasNoise(p.zxy*2.19)+.06*gasNoise(p*4.67);
}
#endif
