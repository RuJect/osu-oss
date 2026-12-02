#include "sh_Utils.h"
#include "sh_Masking.h"

layout(location = 2) in highp vec2 v_TexCoord;
layout(set = 0, binding = 0) uniform lowp texture2D m_Texture;
layout(set = 0, binding = 1) uniform lowp sampler m_Sampler;
layout(std140, set = 1, binding = 0) uniform m_CameraParameters
{
    highp vec4 m_Capture;
    highp vec4 m_View;
    highp vec4 m_Camera;
};
layout(location = 0) out vec4 o_Colour;

void main(void)
{
    vec2 uv = (v_TexCoord - v_TexRect.xy) / (v_TexRect.zw - v_TexRect.xy);
    vec2 screen = m_Capture.xy + uv * m_Capture.zw;
    vec2 source = screen - m_Camera.xy * m_View.z;
    vec2 sourceUV = (source - m_Capture.xy) / m_Capture.zw;
    if (any(lessThan(sourceUV, vec2(0.0))) || any(greaterThan(sourceUV, vec2(1.0))))
        o_Colour = vec4(0.0);
    else
        o_Colour = getRoundedColor(texture(sampler2D(m_Texture, m_Sampler), mix(v_TexRect.xy, v_TexRect.zw, sourceUV)), v_TexCoord);
}
