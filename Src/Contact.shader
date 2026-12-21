Shader "Little Owl/Foot contact" {
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-165" "RenderType"="Transparent" }
  Pass {
   Name "Soft contact"
   Tags { "LightMode"="UniversalForwardOnly" }
   Blend Zero OneMinusSrcAlpha
   ZWrite Off ZTest LEqual Cull Off Offset -1, -1
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma target 3.0
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Varyings {float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half opacity:TEXCOORD1;};
   Varyings Vert(float4 positionOS:POSITION, float2 uv:TEXCOORD0,half4 color:COLOR) {
     Varyings o;
     o.positionCS=TransformObjectToHClip(positionOS.xyz);o.uv=2*uv-1;
     o.opacity=color.a;
     return o;
   }
   half4 Frag(Varyings input):SV_Target {
     float v=saturate(1-dot(input.uv,input.uv));
     return half4(0,0,0,input.opacity*v*v*v);
   }
   ENDHLSL
  }
 }
}
