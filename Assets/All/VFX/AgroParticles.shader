Shader "AgroPack/SoftParticles" {
Properties { _Soft ("Feather",Range(.01,1)) = .9 }
SubShader {
 Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
 Pass {
 Blend SrcAlpha OneMinusSrcAlpha
 ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float _Soft;
 CBUFFER_END
 struct Input { float4 positionOS:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
 struct Out {float4 pos:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
 Out vert(Input v){
  Out o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
  o.pos=TransformObjectToHClip(v.positionOS.xyz); o.uv=v.uv*2-1;o.color=v.color;return o;
 }
 half4 frag(Out i):SV_Target {
  float r=length(i.uv);half4 c=i.color;
  c.a*=1-smoothstep(1-_Soft,1,r);
  if(_Soft<.5)c.rgb+=.43*pow(saturate(1-length(i.uv-float2(-.32,.37))),7);
  return c;
 }
 ENDHLSL
 }
}
}
