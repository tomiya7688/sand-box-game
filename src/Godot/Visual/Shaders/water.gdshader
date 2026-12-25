// 水の材質。出典は仕様書 docs/superpowers/specs/2026-12-13-visual-design.md 第 4.d 節「水」。
// 色・透明度・泡の式と定数は Core（WaterShading / VisualPalette）が出所で、
// WaterMaterialFactory が uniform として渡す。波の式は water_wave.gdshaderinc にある。
// 頂点色: R = depth01、G = shore01、B = amp01、A = 1（MeshConverter が詰める）。
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back;

#include "water_wave.gdshaderinc"

// 時刻の固定（検査用）。負なら TIME を使う。WaterMaterialFactory.SetTimeOverride が書く。
uniform float time_override = -1.0;

uniform float depth_falloff;
uniform float alpha_shallow;
uniform float alpha_deep;
uniform float fresnel_power;
uniform float fresnel_max;
uniform float foam_start;
uniform float foam_end;
uniform float foam_mix;
uniform float foam_pulse_base;
uniform float foam_pulse_amplitude;
uniform float water_roughness;
uniform float water_specular;
uniform float ripple_mix;

uniform vec4 water_shallow : source_color;
uniform vec4 water_deep : source_color;
uniform vec4 foam_color : source_color;
uniform vec4 reflection_color : source_color;
uniform vec4 ripple_color : source_color;

varying vec2 world_xz;
varying float is_top;

// 整数ハッシュによる値ノイズ（外部テクスチャなし）。泡のむらに使う。
uint hash_cell(ivec2 c) {
	uint h = uint(c.x) * 374761393u + uint(c.y) * 668265263u;
	h = (h ^ (h >> 13u)) * 1274126177u;
	return h ^ (h >> 16u);
}

float cell_value(ivec2 c) {
	return float(hash_cell(c)) * (1.0 / 4294967295.0);
}

float value_noise(vec2 p) {
	vec2 f = floor(p);
	vec2 u = fract(p);
	u = u * u * (3.0 - 2.0 * u);
	ivec2 i = ivec2(f);
	float a = cell_value(i);
	float b = cell_value(i + ivec2(1, 0));
	float c = cell_value(i + ivec2(0, 1));
	float d = cell_value(i + ivec2(1, 1));
	return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

void vertex() {
	float t = time_override >= 0.0 ? time_override : TIME;
	vec4 world = MODEL_MATRIX * vec4(VERTEX, 1.0);
	world_xz = world.xz;
	// 上向きの面だけ法線を波の傾きで直す（側面は頂点の法線のまま）
	is_top = step(0.5, (MODEL_MATRIX * vec4(NORMAL, 0.0)).y);
	// すべての水の頂点に同じ式を足す（上面と側面の継ぎ目を割らない）
	VERTEX.y += water_height(world.xz, t) * COLOR.b;
}

void fragment() {
	float t = time_override >= 0.0 ? time_override : TIME;
	float depth01 = COLOR.r;
	float shore01 = COLOR.g;
	float amp01 = COLOR.b;

	float depth_factor = 1.0 - exp(-depth_falloff * depth01);
	vec3 base = mix(water_shallow.rgb, water_deep.rgb, depth_factor);
	float alpha = mix(alpha_shallow, alpha_deep, depth_factor);

	if (is_top > 0.5) {
		vec2 slope = water_slope(world_xz, t) * amp01;
		vec3 normal_world = normalize(vec3(-slope.x, 1.0, -slope.y));
		NORMAL = normalize((VIEW_MATRIX * vec4(normal_world, 0.0)).xyz);
	}

	// 空の反射（フレネル）。SSR は使わない
	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), fresnel_power);
	base = mix(base, reflection_color.rgb, fresnel * fresnel_max);

	// さざ波の光の筋。ずらして流す 2 枚のノイズの和が中央値に近い所を線にする（上面だけ）
	float n = value_noise(world_xz * 1.6 + vec2(t * 0.45, t * 0.2))
			+ value_noise(world_xz * 2.7 - vec2(t * 0.25, t * 0.4));
	float ripple = (1.0 - smoothstep(0.0, 0.16, abs(n - 1.0))) * ripple_mix * is_top;
	base = mix(base, ripple_color.rgb, ripple);
	alpha = max(alpha, ripple);

	// 岸の泡。波の位相と高周波ノイズで揺らす
	float foam = smoothstep(foam_start, foam_end, shore01);
	float wobble = value_noise(world_xz * 4.0);
	foam *= foam_pulse_base + foam_pulse_amplitude * sin(water_foam_phase(world_xz, t) + wobble * 6.2831853);
	foam = clamp(foam, 0.0, 1.0);

	ALBEDO = mix(base, foam_color.rgb, foam * foam_mix);
	ALPHA = max(alpha, foam);
	SPECULAR = water_specular;
	ROUGHNESS = water_roughness;
}
