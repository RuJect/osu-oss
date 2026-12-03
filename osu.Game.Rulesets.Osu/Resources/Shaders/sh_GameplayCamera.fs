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
    // Both axes are measured in field widths, preserving circles at any viewport aspect ratio.
    vec2 p = (screen - m_View.xy) / m_View.z;
    float radius = length(p);
    if (radius > 0.000001)
    {
        float sourceRadius = radius;
        for (int i = 0; i < 10; i++)
            sourceRadius -= (sourceRadius * (1.0 + m_View.w * sourceRadius * sourceRadius) - radius) / (1.0 + 3.0 * m_View.w * sourceRadius * sourceRadius);
        p *= sourceRadius / radius;
    }
    vec2 q = p - m_Camera.xy;
    float sx = sin(m_Camera.z);
    float cx = cos(m_Camera.z);
    float sy = sin(m_Camera.w);
    float cy = cos(m_Camera.w);
    float a = cy + q.x * sy / 2.0;
    float b = sy * sx - q.x * cy * sx / 2.0;
    float c = q.y * sy / 2.0;
    float d = cx - q.y * cy * sx / 2.0;
    float det = a * d - b * c;
    if (abs(det) < 0.00001)
    {
        o_Colour = vec4(0.0);
        return;
    }
    vec2 source = m_View.xy + vec2(q.x * d - b * q.y, a * q.y - c * q.x) / det * m_View.z;
    vec2 sourceUV = (source - m_Capture.xy) / m_Capture.zw;
    if (any(lessThan(sourceUV, vec2(0.0))) || any(greaterThan(sourceUV, vec2(1.0))))
        o_Colour = vec4(0.0);
    else
        o_Colour = getRoundedColor(texture(sampler2D(m_Texture, m_Sampler), mix(v_TexRect.xy, v_TexRect.zw, sourceUV)), v_TexCoord);
}
