// 水面の波の式。出典は仕様書 docs/superpowers/specs/2026-12-13-visual-design.md 第 4.d 節「水」。
// 式と定数の出所は Core（WaterWave / WaterParams）。ここには定数を書かず、
// WaterMaterialFactory が WaterParams.Default の値を下の uniform へ渡す。
// water.gdshader と比較用シェーダの両方がこのファイルを #include する（式を 1 箇所にする）。

uniform vec3 wave_amp;        // 各波の振幅 A_i
uniform vec3 wave_wavelength; // 各波の波長 λ_i
uniform vec3 wave_speed;      // 各波の速さ
uniform vec3 wave_phase;      // 各波の初期位相 φ_i
uniform vec2 wave_dir0;       // 各波の進行方向（正規化しない。ここで正規化する）
uniform vec2 wave_dir1;
uniform vec2 wave_dir2;

// 1 本の波の寄与。戻り値は (h, ∂h/∂x, ∂h/∂z)。
// k = normalize(dir) * 2π/λ、ω = 2π/λ * 速さ、h = A sin(k·(x,z) + ωt + φ)。
vec3 water_wave_term(vec2 dir, float amp, float wavelength, float speed, float phase, vec2 xz, float t) {
	float wavenumber = 6.283185307179586 / wavelength;
	vec2 k = normalize(dir) * wavenumber;
	float omega = wavenumber * speed;
	float arg = dot(k, xz) + omega * t + phase;
	float c = amp * cos(arg);
	return vec3(amp * sin(arg), c * k.x, c * k.y);
}

// 3 本の波の和。x が高さ、yz が傾き（∂h/∂x, ∂h/∂z）。
vec3 water_sum(vec2 xz, float t) {
	return water_wave_term(wave_dir0, wave_amp.x, wave_wavelength.x, wave_speed.x, wave_phase.x, xz, t)
		+ water_wave_term(wave_dir1, wave_amp.y, wave_wavelength.y, wave_speed.y, wave_phase.y, xz, t)
		+ water_wave_term(wave_dir2, wave_amp.z, wave_wavelength.z, wave_speed.z, wave_phase.z, xz, t);
}

// 水面の高さ h(x, z, t)。
float water_height(vec2 xz, float t) {
	return water_sum(xz, t).x;
}

// 水面の傾き (∂h/∂x, ∂h/∂z)。法線は (-hx, 1, -hz)。
vec2 water_slope(vec2 xz, float t) {
	return water_sum(xz, t).yz;
}

// 泡の揺れに使う、1 本目の波の位相（sin の引数の一部）。
float water_foam_phase(vec2 xz, float t) {
	float wavenumber = 6.283185307179586 / wave_wavelength.x;
	vec2 k = normalize(wave_dir0) * wavenumber;
	return dot(k, xz) + wavenumber * wave_speed.x * t + wave_phase.x;
}
