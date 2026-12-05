//! nbody of pyperformance (../pyperformance/bm_nbody), the N-body program of the Computer Language Benchmarks
//! Game, as a Rust developer writes it: the same steps, on an array of bodies. Under the licenses of
//! ../pyperformance/COPYING and LICENSE-BENCHMARKS-GAME.

use std::time::Instant;

const ITERATIONS: usize = 100_000;
const SOLAR_MASS: f64 = 4.0 * std::f64::consts::PI * std::f64::consts::PI;
const DAYS_PER_YEAR: f64 = 365.24;

#[derive(Clone, Copy)]
struct Body {
    position: [f64; 3],
    velocity: [f64; 3],
    mass: f64,
}

fn advance(bodies: &mut [Body], dt: f64, steps: usize) {
    for _ in 0..steps {
        for i in 0..bodies.len() {
            let (left, right) = bodies.split_at_mut(i + 1);
            let a = &mut left[i];
            for b in right {
                let dx = a.position[0] - b.position[0];
                let dy = a.position[1] - b.position[1];
                let dz = a.position[2] - b.position[2];
                let distance2 = dx * dx + dy * dy + dz * dz;
                let mag = dt / (distance2 * distance2.sqrt());
                let a_mass = a.mass * mag;
                let b_mass = b.mass * mag;
                a.velocity[0] -= dx * b_mass;
                a.velocity[1] -= dy * b_mass;
                a.velocity[2] -= dz * b_mass;
                b.velocity[0] += dx * a_mass;
                b.velocity[1] += dy * a_mass;
                b.velocity[2] += dz * a_mass;
            }
        }
        for body in bodies.iter_mut() {
            for (p, v) in body.position.iter_mut().zip(body.velocity) {
                *p += dt * v;
            }
        }
    }
}

fn energy(bodies: &[Body]) -> f64 {
    let mut e = 0.0;
    for (i, a) in bodies.iter().enumerate() {
        for b in &bodies[i + 1..] {
            let dx = a.position[0] - b.position[0];
            let dy = a.position[1] - b.position[1];
            let dz = a.position[2] - b.position[2];
            e -= a.mass * b.mass / (dx * dx + dy * dy + dz * dz).sqrt();
        }
    }
    for body in bodies {
        let [vx, vy, vz] = body.velocity;
        e += body.mass * (vx * vx + vy * vy + vz * vz) / 2.0;
    }
    e
}

fn offset_momentum(bodies: &mut [Body]) {
    let mut momentum = [0.0; 3];
    for body in bodies.iter() {
        for (p, v) in momentum.iter_mut().zip(body.velocity) {
            *p -= v * body.mass;
        }
    }
    let sun = &mut bodies[0];
    for (v, p) in sun.velocity.iter_mut().zip(momentum) {
        *v = p / sun.mass;
    }
}

fn main() {
    let runs: usize = std::env::args()
        .nth(1)
        .and_then(|arg| arg.parse().ok())
        .unwrap_or(1);
    let mut bodies = [
        Body {
            position: [0.0; 3],
            velocity: [0.0; 3],
            mass: SOLAR_MASS,
        },
        Body {
            position: [
                4.841_431_442_464_721,
                -1.160_320_044_027_428_4,
                -0.103_622_044_471_123_11,
            ],
            velocity: [
                1.660_076_642_744_037e-3 * DAYS_PER_YEAR,
                7.699_011_184_197_404e-3 * DAYS_PER_YEAR,
                -6.904_600_169_720_63e-5 * DAYS_PER_YEAR,
            ],
            mass: 9.547_919_384_243_266e-4 * SOLAR_MASS,
        },
        Body {
            position: [
                8.343_366_718_244_58,
                4.124_798_564_124_305,
                -0.403_523_417_114_321_4,
            ],
            velocity: [
                -2.767_425_107_268_624e-3 * DAYS_PER_YEAR,
                4.998_528_012_349_172e-3 * DAYS_PER_YEAR,
                2.304_172_975_737_639_3e-5 * DAYS_PER_YEAR,
            ],
            mass: 2.858_859_806_661_308e-4 * SOLAR_MASS,
        },
        Body {
            position: [
                12.894_369_562_139_131,
                -15.111_151_401_698_631,
                -0.223_307_578_892_655_73,
            ],
            velocity: [
                2.964_601_375_647_616e-3 * DAYS_PER_YEAR,
                2.378_471_739_594_809_5e-3 * DAYS_PER_YEAR,
                -2.965_895_685_402_375_6e-5 * DAYS_PER_YEAR,
            ],
            mass: 4.366_244_043_351_563e-5 * SOLAR_MASS,
        },
        Body {
            position: [
                15.379_697_114_850_917,
                -25.919_314_609_987_964,
                0.179_258_772_950_371_18,
            ],
            velocity: [
                2.680_677_724_903_893_2e-3 * DAYS_PER_YEAR,
                1.628_241_700_382_423e-3 * DAYS_PER_YEAR,
                -9.515_922_545_197_159e-5 * DAYS_PER_YEAR,
            ],
            mass: 5.151_389_020_466_114_5e-5 * SOLAR_MASS,
        },
    ];
    for _ in 0..runs {
        offset_momentum(&mut bodies);
        let start = Instant::now();
        energy(&bodies);
        advance(&mut bodies, 0.01, ITERATIONS);
        energy(&bodies);
        eprintln!("loop {:?}", start.elapsed().as_secs_f64());
    }
    println!("{:.9}", energy(&bodies));
}
