// Articulate a live reference to the installed Ibis squad. No game texture or mesh in the bundle.
Shader "LittleOwl/Formation" {
Properties {
    [MainTexture] _BaseMap("Colour",2D)="white" {}
    [MainColor] _BaseColor("Tint",Color)=(1,1,1,1)
    [Normal] _BumpMap("Weave",2D)="bump" {}
    _MetallicGlossMap("Finish",2D)="white" {}
    _OcclusionMap("Seams",2D)="white" {}
    _BumpScale("Normal",Float)=1
    _Smoothness("Smoothness",Float)=1
    _Metallic("Metal",Float)=1
    _OcclusionStrength("AO",Float)=1
    [PerRendererData] _OwlSlot("Pose slot",Float)=0
    _Bind("Bone indices and weights",2D)="black" {}
}
SubShader {
    Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
    ZWrite On
    Cull Back
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    TEXTURE2D(_Bind);
    StructuredBuffer<float4x4> _OwlPose;
    UNITY_INSTANCING_BUFFER_START(GuardData)
        UNITY_DEFINE_INSTANCED_PROP(float, _OwlSlot)
    UNITY_INSTANCING_BUFFER_END(GuardData)
    // Two packed bone indices, one validity bit, a third index and two normalized weights.
    // The entire group stays owned by the game. Only the selected passenger enters a render pass.
    bool pose(uint id, inout float4 pos, inout float3 norm, inout float4 tanOS) {
        float4 blend=LOAD_TEXTURE2D(_Bind,uint2(id&255,id>>8));
        uint2 ids=uint2(blend.rg*255+.5);
        if(ids.y<16) return false;
        uint baseID=(uint)(UNITY_ACCESS_INSTANCED_PROP(GuardData,_OwlSlot)+.5)*16;
        float4x4 joint=_OwlPose[baseID+(ids.x&15)]*(1-blend.b-blend.a)+_OwlPose[baseID+(ids.x>>4)]*blend.b+_OwlPose[baseID+(ids.y&15)]*blend.a;
        pos=mul(joint,pos);
        norm=normalize(mul((float3x3)joint,norm));
        tanOS.xyz=normalize(mul((float3x3)joint,tanOS.xyz));
        return true;
    }
    ENDHLSL
    Pass {
        Name "Forward"
        Tags { "LightMode"="UniversalForward" }
        HLSLPROGRAM
        #pragma target 4.5
        #pragma multi_compile_instancing
        #pragma vertex Fit
        #pragma fragment LitPassFragment
        #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
        #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
        #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
        #pragma multi_compile_fragment _ _SHADOWS_SOFT
        #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
        #pragma multi_compile_fog
        #define _NORMALMAP 1
        #define _OCCLUSIONMAP 1
        #define _METALLICSPECGLOSSMAP 1
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
        Varyings Fit(Attributes v,uint id:SV_VertexID) {
            UNITY_SETUP_INSTANCE_ID(v);
            if(pose(id,v.positionOS,v.normalOS,v.tangentOS))return LitPassVertex(v);
            Varyings z=(Varyings)0;z.positionCS=float4(-2,-2,-2,1);return z;
        }
        ENDHLSL
    }
    Pass {
        Name "GBuffer"
        Tags { "LightMode"="UniversalGBuffer" }
        ZWrite On ZTest LEqual
        HLSLPROGRAM
        #pragma target 4.5
        #pragma multi_compile_instancing
        #pragma vertex FitOpaque
        #pragma fragment LitGBufferPassFragment
        #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
        #pragma multi_compile_fragment _ _RENDER_PASS_ENABLED
        #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
        #pragma multi_compile_fragment _ _WRITE_RENDERING_LAYERS
        #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
        #define _NORMALMAP 1
        #define _OCCLUSIONMAP 1
        #define _METALLICSPECGLOSSMAP 1
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitGBufferPass.hlsl"
        Varyings FitOpaque(Attributes v,uint id:SV_VertexID) {
            UNITY_SETUP_INSTANCE_ID(v);
            if(pose(id,v.positionOS,v.normalOS,v.tangentOS))return LitGBufferPassVertex(v);
            Varyings z=(Varyings)0;z.positionCS=float4(-2,-2,-2,1);return z;
        }
        ENDHLSL
    }
    Pass {
        Name "ShadowCaster"
        Tags { "LightMode"="ShadowCaster" }
        ZWrite On ZTest LEqual ColorMask 0
        HLSLPROGRAM
        #pragma target 4.5
        #pragma multi_compile_instancing
        #pragma vertex FitShadow
        #pragma fragment ShadowPassFragment
        #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
        Varyings FitShadow(Attributes v,uint id:SV_VertexID) {
            float4 t=float4(1,0,0,1);
            UNITY_SETUP_INSTANCE_ID(v);
            if(pose(id,v.positionOS,v.normalOS,t))return ShadowPassVertex(v);
            Varyings z=(Varyings)0;z.positionCS=float4(-2,-2,-2,1);return z;
        }
        ENDHLSL
    }
    Pass {
        Name "DepthNormals"
        Tags { "LightMode"="DepthNormals" }
        ZWrite On
        HLSLPROGRAM
        #pragma target 4.5
        #pragma multi_compile_instancing
        #pragma vertex FitNormal
        #pragma fragment DepthNormalsFragment
        #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
        #pragma multi_compile_fragment _ _WRITE_RENDERING_LAYERS
        #define _NORMALMAP 1
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
        Varyings FitNormal(Attributes v,uint id:SV_VertexID) {
            UNITY_SETUP_INSTANCE_ID(v);
            if(pose(id,v.positionOS,v.normal,v.tangentOS))return DepthNormalsVertex(v);
            Varyings z=(Varyings)0;z.positionCS=float4(-2,-2,-2,1);return z;
        }
        ENDHLSL
    }
    Pass {
        Name "DepthOnly"
        Tags { "LightMode"="DepthOnly" }
        ColorMask R
        HLSLPROGRAM
        #pragma target 4.5
        #pragma multi_compile_instancing
        #pragma vertex FitDepth
        #pragma fragment DepthOnlyFragment
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
        Varyings FitDepth(Attributes v,uint id:SV_VertexID) {
            float4 t=float4(1,0,0,1);float3 n=float3(0,1,0);
            UNITY_SETUP_INSTANCE_ID(v);
            if(pose(id,v.position,n,t))return DepthOnlyVertex(v);
            Varyings z=(Varyings)0;z.positionCS=float4(-2,-2,-2,1);return z;
        }
        ENDHLSL
    }
}
}
