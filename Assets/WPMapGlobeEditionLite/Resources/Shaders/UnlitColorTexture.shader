Shader "World Political Map/Unlit Color Texture" {
    Properties {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Texture", 2D) = "white"
    }
   SubShader {
       ZWrite On
       Cull Back
       Tags {
       	"Queue"="Geometry"
       }
             Pass {
        CGPROGRAM
        #pragma vertex vert 
        #pragma fragment frag
        #pragma fragmentoption ARB_precision_hint_fastest
        #include "UnityCG.cginc"

        sampler2D _MainTex;
        fixed4 _Color;

        struct appdata {
            float4 vertex : POSITION;
            half2 texcoord: TEXCOORD0;
        };

        struct v2f {
            float4 pos : SV_POSITION;
            half2 uv: TEXCOORD0;
        };
        
        v2f vert(appdata v) {
            v2f o;
            o.pos = UnityObjectToClipPos(v.vertex);
            o.uv = v.texcoord;
            return o;
        }
        
        fixed4 frag(v2f i) : SV_Target {
            fixed4 p = tex2D(_MainTex, i.uv);
            return p * _Color;                  
        }
            
        ENDCG
    }
        
    }
}