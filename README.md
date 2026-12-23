# Black Hole Rendering in Unity

**Authors:** Min Jun (Brian) Kim, Judy AlQabbani, Sammitha Thavarekere, Mengying Jin  
**Tech Stack:** Unity, C#, HLSL Shaders

## Overview
This project explores real-time and physically based black hole rendering in Unity by simulating gravitational lensing and visualizing a relativistic accretion disk. We implemented and benchmarked three distinct rendering pipelines to evaluate the tradeoffs between physical accuracy, visual quality, and real-time performance:

1. **Ray Marching (Reference):** Numerically integrates curved light trajectories per pixel through Schwarzschild spacetime.
2. **Baked Rendering:** Precomputes light-bending trajectories into lookup tables (LUTs) for real-time rendering without per-frame ray stepping.
3. **Screen-Space Rendering:** Approximates gravitational lensing and accretion disk volumetrics using layered 2D/3D screen-space shaders.

---

## Rendering Methods

### 1. Ray Marching (Physically Based Reference)
Treats gravity around a non-rotating Schwarzschild black hole ($M = 0.25$) in isotropic coordinates as an optical medium with refractive index $n(\rho) = \frac{(1+q)^3}{1-q}$, where $q = \frac{M}{2\rho}$.
* **Integration:** Steps rays per pixel using a second-order midpoint method with adaptive step sizes (smaller near the event horizon, larger far away).
* **Termination Conditions:** Evaluates horizon capture (black), sky escape (star field lookup), thin-disk intersection ($6M$ to $20M$), or step timeout ($20,000$ steps).
* **Relativistic Shading:** Computes accretion disk color using a thin-disk temperature profile, gravitational + orbital Doppler redshift factor $g$, $g^4$ relativistic beaming brightness scaling, blackbody color at $g \cdot T$, $n \times n$ HDR sub-pixel supersampling, and ACES tone mapping.

### 2. Baked Rendering (Lookup Tables)
Exploits the planar symmetry of Schwarzschild geodesics so every ray from a camera at a fixed distance is uniquely parameterized by its angle $\alpha$ relative to the black hole center.
* **Bake Pass (~1 ms, 16 MB):** Traces $4096$ rays densely sampled near the critical angle using an $\text{asinh}$ warp:
  * **Table 1:** Stores ray outcome (captured, escaped, timed out) and escape direction.
  * **Table 2 ($4096 \times 1024$):** Stores radial distance $R$ across swept angles $\phi \in [0, 3\pi]$ ($1.5$ orbits).
* **Render Pass:** Computes $\alpha$ per pixel, solves for disk plane intersections ($\phi_0, \phi_0+\pi, \phi_0+2\pi$), bilinearly interpolates $R$, and applies closed-form redshift shading and tone mapping.

### 3. Screen-Space Rendering (Shader Approximation)
Recreates the visual appearance of a black hole without tracing curved geodesics.
* **Lensing Distortion:** Projects the black hole's 3D position to screen space, draws the central shadow, and remaps background UV coordinates out to $3.6\times$ the shadow radius.
* **Layered Disk & Volume:** Renders a thin photon ring, upper/lower lensed arcs filled with procedural simplex noise, and a horizontal gas volume sampled over $48$ straight raymarching steps with animated multi-scale simplex noise and post-process bloom.

---

## Performance & Validation

### Performance Benchmarks
Measured at **1920×1080** on an **NVIDIA RTX 4080 SUPER** in Unity Editor Play mode (averaged over 3 runs):

| Method | FPS | Frame Time | Speedup vs. Baseline |
| :--- | :---: | :---: | :---: |
| **Ray Marching** | 9.9 FPS | 101.00 ms | 1× (Baseline) |
| **Baked Rendering** | **817.5 FPS** | **1.21 ms** | **83×** |
| **Screen-Space** | 720.5 FPS | 1.35 ms | 73× |

### Numerical Validation
* **Physics Accuracy:** Validated the ray marcher's critical impact parameter ($b_c = 3\sqrt{3}M \approx 1.299$), deflection angles against an exact CPU Schwarzschild orbit integrator, step-halving convergence, and step timeout behavior ($20,000$ vs. $40,000$ steps).
* **Baked Fidelity:** Across 7 camera viewpoints (distances $6M$–$20M$, elevations $3^\circ$–$85^\circ$), baked rendering achieved a mean absolute disk color difference of **$0.00013$–$0.00064$** (on a $0$–$1$ scale) compared to ray marching, with at most **$0.014\%$** of pixels differing by $>0.05$.

---

## Team Contributions
* **Sammitha Thavarekere:** Implemented ray marching, camera orbit controls, ray deflection & integration testing, and co-developed baked rendering.
* **Judy AlQabbani:** Implemented ray marching, camera orbit controls, numerical convergence, critical impact parameter validation, near-horizon testing, and performance validation.
* **Min Jun (Brian) Kim:** Co-developed baked rendering and implemented the procedural star field, fullscreen rendering, and performance benchmarks.
* **Mengying Jin:** Implemented the screen-space accretion disk and maintained early development documentation.

---

## References
1. James, O., von Tunzelmann, E., Franklin, P., & Thorne, K. S. (2015). *Gravitational lensing by spinning black holes in astrophysics, and in the movie Interstellar*. Classical and Quantum Gravity, 32(6), 065001. [DOI: 10.1088/0264-9381/32/6/065001](https://doi.org/10.1088/0264-9381/32/6/065001)
2. Bruneton, E. (2020). *Real-time High-Quality Rendering of Non-Rotating Black Holes*. [arXiv:2010.08735](https://arxiv.org/abs/2010.08735)
3. Flick, J. *Simplex Noise: Simplexes and Radial Kernels*. [Catlike Coding](https://catlikecoding.com/unity/tutorials/pseudorandom-noise/simplex-noise/)
4. Ross-Ning. *Shader Programming — How to Render a Black Hole?* [Bilibili](https://www.bilibili.com/en/video/BV19a4y17721/)
