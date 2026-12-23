shader_type canvas_item;

// Вода привязана к миру, а не к экрану: камера передаёт свою позицию и масштаб.
uniform vec2 cam_pos = vec2(0.0);
uniform float zoom = 1.0;
uniform vec2 view_size = vec2(1280.0, 720.0);
uniform vec4 deep_color : source_color = vec4(0.04, 0.24, 0.42, 1.0);
uniform vec4 shallow_color : source_color = vec4(0.13, 0.62, 0.74, 1.0);
uniform vec4 foam_color : source_color = vec4(1.0, 1.0, 1.0, 1.0);

float hash(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x),
		mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x),
		u.y);
}

float fbm(vec2 p) {
	float v = 0.0;
	float a = 0.5;
	for (int i = 0; i < 4; i++) {
		v += a * noise(p);
		p = p * 2.0 + vec2(17.0, 9.0);
		a *= 0.5;
	}
	return v;
}

void fragment() {
	vec2 world = cam_pos + (UV - vec2(0.5)) * view_size / zoom;
	vec2 p = world * 0.004;
	float t = TIME * 0.07;

	float n1 = fbm(p + vec2(t, t * 0.6));
	float n2 = fbm(p * 1.7 - vec2(t * 0.8, -t));
	float h = (n1 + n2) * 0.5;

	vec3 col = mix(deep_color.rgb, shallow_color.rgb, smoothstep(0.30, 0.72, h));

	// светлые гребни волн
	float ridge = 1.0 - abs(2.0 * fbm(p * 3.0 + vec2(t * 2.0, -t)) - 1.0);
	col += vec3(0.10, 0.13, 0.14) * smoothstep(0.80, 0.97, ridge);

	// мелкая пена
	float sp = smoothstep(0.74, 0.82, fbm(p * 6.0 + vec2(-t * 3.0, t * 2.0)));
	col = mix(col, foam_color.rgb, sp * 0.22);

	// виньетка по краям экрана
	float vig = smoothstep(0.45, 0.95, length(UV - vec2(0.5)) * 1.4);
	col *= 1.0 - 0.35 * vig;

	COLOR = vec4(col, 1.0);
}
