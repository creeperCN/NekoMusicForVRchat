// SPDX-License-Identifier: AGPL-3.0-only
  float4 _KtvLights;
  Texture2D<float4> _AudioTexture;
  float3 KtvStrip(float3 w, float3 tint){
    float3 warm=float3(1,.69,.39);
    float gain=sqrt(saturate(_KtvLights.x));
    float3 idle=warm*gain;
    if (_KtvLights.z<=0 || gain<=0) return idle;
    // AudioLink 3.x ALPASS_FILTEREDAUDIOLINK. Lower columns smooth over a longer window.
    int tap=_KtvLights.y>.5 ? 4 : 13;
    float low=saturate(_AudioTexture.Load(int3(tap,28,0)).r);
    float mid=saturate(max(_AudioTexture.Load(int3(tap,29,0)).r,_AudioTexture.Load(int3(tap,30,0)).r));
    float high=saturate(_AudioTexture.Load(int3(tap,31,0)).r);
    float energy=smoothstep(.015,.25,max(low,max(mid,high)));
    float travel=.5+.5*sin(dot(w,float3(1.95,2.35,-1.6))-_Time.y*lerp(3.2,1.4,_KtvLights.y));
    float3 rose=float3(1,.36,.61), blue=float3(.31,.73,1);
    float3 tone=lerp(tint,lerp(rose,blue,saturate(.15+mid*.85)),.65);
    tone=lerp(tone,float3(.84,.98,1),travel*high*.76);
    float pulse=lerp(.83,.96,_KtvLights.y)+low*lerp(.76,.42,_KtvLights.y);
    return lerp(idle,(tone+.13*low)*gain*pulse,energy*saturate(_KtvLights.z));
  }
