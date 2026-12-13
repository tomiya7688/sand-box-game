// 波の式の比較ハーネス（R4）。出典は仕様書 docs/superpowers/specs/2026-12-13-visual-design.md 第 7 節 R4。
// 画素 i（0..15）ごとに (x, z) を決め、water_wave.gdshaderinc の式で高さ h を求め、
// (h + 限界) / (2 * 限界) を 16 ビットに分けて R（上位 8 ビット）と G（下位 8 ビット）へ書く。
// C#（WaterParityCheck）は読み戻した画素から h を復元し、Core の WaterWave.Height と比べる。
shader_type canvas_item;

#include "water_wave.gdshaderinc"

// 比較する時刻（WaterParityCheck が撮影ごとに書く）
uniform float check_time = 0.0;
// 高さの限界（WaterParams.Default.MaxHeight）。C# と同じ値を渡す
uniform float height_limit = 0.077;

void fragment() {
	float i = floor(FRAGCOORD.x);
	float x = i * 1.37 - 9.0;
	float z = i * 0.61 + 2.0;
	float h = water_height(vec2(x, z), check_time);
	float n = clamp((h + height_limit) / (2.0 * height_limit), 0.0, 1.0);
	float v = floor(n * 65535.0 + 0.5);
	float hi = floor(v / 256.0);
	float lo = v - hi * 256.0;
	COLOR = vec4(hi / 255.0, lo / 255.0, 0.0, 1.0);
}
