#ifndef FLEET_WATER_PIXEL_INCLUDED
#define FLEET_WATER_PIXEL_INCLUDED

float WaterPixelSize()
{
    return max(1.0, _ScreenParams.x / 270.0);
}

// Match the sky's virtual pixel density. Sample the shape at the center
// of a screen cell while keeping the camera, sprite geometry and tint intact.
float2 WaterPixelSample(float2 value, float2 screenPosition)
{
    float pixelSize = WaterPixelSize();
    float2 offset = (0.5 - frac(screenPosition / pixelSize)) * pixelSize;
    return value + ddx(value) * offset.x + ddy(value) * offset.y;
}

float WaterPixelTone(float value, float levels)
{
    return floor(saturate(value) * levels + 0.5) / levels;
}

#endif
