// Written by hand: the Rust that the compiler must emit for main.race.

//! nbody of pyperformance (../pyperformance/bm_nbody), ported line by line: the N-body program of the
//! Computer Language Benchmarks Game, contributed by Kevin Carson, modified by Tupteq, Fredrik
//! Johansson and Daniel Nanz, under the licenses of ../pyperformance/COPYING and
//! LICENSE-BENCHMARKS-GAME. A pair holds the positions of two bodies, since Race keeps one body in
//! one place only.

use std::env;
use std::time::Instant;

const ITERATIONS: i64 = 100_000;
const PI: f64 = 3.14159265358979323;
const SOLAR_MASS: f64 = 4.0 * PI * PI;
const DAYS_PER_YEAR: f64 = 365.24;

#[derive(Debug, Clone, Copy, PartialEq)]
struct Body {
    position: [f64; 3],
    velocity: [f64; 3],
    mass: f64,
}

/// The pairs of itertools.combinations(bodies, 2), as positions.
fn combinations(count: i64) -> Vec<(i64, i64)> {
    let mut result: Vec<(i64, i64)> = Vec::new();
    for x in 0..count - 1 {
        for y in x + 1..count {
            result.push((x, y));
        }
    }
    result
}

fn advance(dt: f64, n: i64, bodies: &mut [Body], pairs: &[(i64, i64)]) {
    for _ in 0..n {
        for &(a, b) in pairs {
            let dx = race_std::item(bodies, a).position[0] - race_std::item(bodies, b).position[0];
            let dy = race_std::item(bodies, a).position[1] - race_std::item(bodies, b).position[1];
            let dz = race_std::item(bodies, a).position[2] - race_std::item(bodies, b).position[2];
            let mag = dt * (dx * dx + dy * dy + dz * dz).powf(-1.5);
            let b1m = race_std::item(bodies, a).mass * mag;
            let b2m = race_std::item(bodies, b).mass * mag;
            race_std::item_mut(bodies, a).velocity[0] -= dx * b2m;
            race_std::item_mut(bodies, a).velocity[1] -= dy * b2m;
            race_std::item_mut(bodies, a).velocity[2] -= dz * b2m;
            race_std::item_mut(bodies, b).velocity[0] += dx * b1m;
            race_std::item_mut(bodies, b).velocity[1] += dy * b1m;
            race_std::item_mut(bodies, b).velocity[2] += dz * b1m;
        }
        for body in bodies.iter_mut() {
            body.position[0] += dt * body.velocity[0];
            body.position[1] += dt * body.velocity[1];
            body.position[2] += dt * body.velocity[2];
        }
    }
}

fn report_energy(bodies: &[Body], pairs: &[(i64, i64)], e: f64) -> f64 {
    let mut energy = e;
    for &(a, b) in pairs {
        let dx = race_std::item(bodies, a).position[0] - race_std::item(bodies, b).position[0];
        let dy = race_std::item(bodies, a).position[1] - race_std::item(bodies, b).position[1];
        let dz = race_std::item(bodies, a).position[2] - race_std::item(bodies, b).position[2];
        energy -= (race_std::item(bodies, a).mass * race_std::item(bodies, b).mass)
            / (dx * dx + dy * dy + dz * dz).powf(0.5);
    }
    for &body in bodies {
        let (vx, vy, vz) = (body.velocity[0], body.velocity[1], body.velocity[2]);
        energy += body.mass * (vx * vx + vy * vy + vz * vz) / 2.0;
    }
    energy
}

fn offset_momentum(reference: i64, bodies: &mut [Body]) {
    let mut px: f64 = 0.0;
    let mut py: f64 = 0.0;
    let mut pz: f64 = 0.0;
    for &body in bodies.iter() {
        px -= body.velocity[0] * body.mass;
        py -= body.velocity[1] * body.mass;
        pz -= body.velocity[2] * body.mass;
    }
    let m = race_std::item(bodies, reference).mass;
    race_std::item_mut(bodies, reference).velocity[0] = px / m;
    race_std::item_mut(bodies, reference).velocity[1] = py / m;
    race_std::item_mut(bodies, reference).velocity[2] = pz / m;
}

fn bench_nbody(
    loops: i64,
    reference: i64,
    iterations: i64,
    bodies: &mut [Body],
    pairs: &[(i64, i64)],
) -> f64 {
    offset_momentum(reference, bodies);
    let start = Instant::now();
    for _ in 0..loops {
        report_energy(bodies, pairs, 0.0);
        advance(0.01, iterations, bodies, pairs);
        report_energy(bodies, pairs, 0.0);
    }
    start.elapsed().as_secs_f64()
}

/// SYSTEM: the sun and the four giant planets.
fn system() -> Vec<Body> {
    vec![
        Body {
            position: [0.0, 0.0, 0.0],
            velocity: [0.0, 0.0, 0.0],
            mass: SOLAR_MASS,
        },
        Body {
            position: [
                4.84143144246472090e+00,
                -1.16032004402742839e+00,
                -1.03622044471123109e-01,
            ],
            velocity: [
                1.66007664274403694e-03 * DAYS_PER_YEAR,
                7.69901118419740425e-03 * DAYS_PER_YEAR,
                -6.90460016972063023e-05 * DAYS_PER_YEAR,
            ],
            mass: 9.54791938424326609e-04 * SOLAR_MASS,
        },
        Body {
            position: [
                8.34336671824457987e+00,
                4.12479856412430479e+00,
                -4.03523417114321381e-01,
            ],
            velocity: [
                -2.76742510726862411e-03 * DAYS_PER_YEAR,
                4.99852801234917238e-03 * DAYS_PER_YEAR,
                2.30417297573763929e-05 * DAYS_PER_YEAR,
            ],
            mass: 2.85885980666130812e-04 * SOLAR_MASS,
        },
        Body {
            position: [
                1.28943695621391310e+01,
                -1.51111514016986312e+01,
                -2.23307578892655734e-01,
            ],
            velocity: [
                2.96460137564761618e-03 * DAYS_PER_YEAR,
                2.37847173959480950e-03 * DAYS_PER_YEAR,
                -2.96589568540237556e-05 * DAYS_PER_YEAR,
            ],
            mass: 4.36624404335156298e-05 * SOLAR_MASS,
        },
        Body {
            position: [
                1.53796971148509165e+01,
                -2.59193146099879641e+01,
                1.79258772950371181e-01,
            ],
            velocity: [
                2.68067772490389322e-03 * DAYS_PER_YEAR,
                1.62824170038242295e-03 * DAYS_PER_YEAR,
                -9.51592254519715870e-05 * DAYS_PER_YEAR,
            ],
            mass: 5.15138902046611451e-05 * SOLAR_MASS,
        },
    ]
}

fn main() {
    let runs = env::args().skip(1).collect::<Vec<String>>()[0]
        .parse::<i64>()
        .unwrap_or(1);
    let mut bodies = system();
    let pairs = combinations(bodies.len() as i64);
    for _ in 0..runs {
        bodies = system();
        let seconds = bench_nbody(1, 0, ITERATIONS, &mut bodies, &pairs);
        eprintln!("loop {seconds:?}");
    }
    println!("{:.9}", report_energy(&bodies, &pairs, 0.0));
}
