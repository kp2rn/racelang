//! raytrace of pyperformance (../pyperformance/bm_raytrace), a simple raytracer, "Copyright Callum and Tony
//! Garnock-Jones, 2008", under the MIT license (its text is in ../pyperformance/COPYING), as a Rust developer writes
//! it: one vector type with its operators, shapes in an enum, no list built for each ray. The arithmetic is the one of
//! the Python, in the same order, so the image is the same.

use std::f64::consts::PI;
use std::ops::{Add, Mul, Sub};
use std::time::Instant;

const WIDTH: usize = 200;
const HEIGHT: usize = 200;
const EPSILON: f64 = 0.00001;

type Colour = (f64, f64, f64);

#[derive(Clone, Copy, Debug, PartialEq)]
struct Vec3 {
    x: f64,
    y: f64,
    z: f64,
}

const fn vec3(x: f64, y: f64, z: f64) -> Vec3 {
    Vec3 { x, y, z }
}

impl Add for Vec3 {
    type Output = Vec3;

    fn add(self, other: Vec3) -> Vec3 {
        vec3(self.x + other.x, self.y + other.y, self.z + other.z)
    }
}

impl Sub for Vec3 {
    type Output = Vec3;

    fn sub(self, other: Vec3) -> Vec3 {
        vec3(self.x - other.x, self.y - other.y, self.z - other.z)
    }
}

impl Mul<f64> for Vec3 {
    type Output = Vec3;

    fn mul(self, factor: f64) -> Vec3 {
        vec3(factor * self.x, factor * self.y, factor * self.z)
    }
}

impl Vec3 {
    fn dot(self, other: Vec3) -> f64 {
        (self.x * other.x) + (self.y * other.y) + (self.z * other.z)
    }

    fn cross(self, other: Vec3) -> Vec3 {
        vec3(
            self.y * other.z - self.z * other.y,
            self.z * other.x - self.x * other.z,
            self.x * other.y - self.y * other.x,
        )
    }

    fn normalized(self) -> Vec3 {
        self * (1.0 / self.dot(self).sqrt())
    }

    fn reflect_through(self, normal: Vec3) -> Vec3 {
        self - normal * self.dot(normal) * 2.0
    }
}

#[derive(Clone, Copy)]
struct Ray {
    point: Vec3,
    vector: Vec3,
}

impl Ray {
    fn new(point: Vec3, vector: Vec3) -> Ray {
        Ray {
            point,
            vector: vector.normalized(),
        }
    }

    fn point_at(self, t: f64) -> Vec3 {
        self.point + self.vector * t
    }
}

enum Shape {
    Sphere { centre: Vec3, radius: f64 },
    Halfspace { normal: Vec3 },
}

impl Shape {
    fn intersection_time(&self, ray: Ray) -> Option<f64> {
        match *self {
            Shape::Sphere { centre, radius } => {
                let cp = centre - ray.point;
                let v = cp.dot(ray.vector);
                let discriminant = (radius * radius) - (cp.dot(cp) - v * v);
                (discriminant >= 0.0).then(|| v - discriminant.sqrt())
            }
            Shape::Halfspace { normal } => {
                let v = ray.vector.dot(normal);
                (v != 0.0).then(|| 1.0 / -v)
            }
        }
    }

    fn normal_at(&self, p: Vec3) -> Vec3 {
        match *self {
            Shape::Sphere { centre, .. } => (p - centre).normalized(),
            Shape::Halfspace { normal } => normal,
        }
    }
}

struct Surface {
    base_colour: Colour,
    other_colour: Option<Colour>,
    specular: f64,
    lambert: f64,
}

impl Surface {
    fn simple(base_colour: Colour) -> Surface {
        Surface {
            base_colour,
            other_colour: None,
            specular: 0.2,
            lambert: 0.6,
        }
    }

    fn checkerboard() -> Surface {
        Surface {
            other_colour: Some((0.0, 0.0, 0.0)),
            ..Surface::simple((1.0, 1.0, 1.0))
        }
    }

    fn ambient(&self) -> f64 {
        1.0 - self.specular - self.lambert
    }

    fn base_colour_at(&self, p: Vec3) -> Colour {
        let square = (p.x.abs() + 0.5) as i64 + (p.y.abs() + 0.5) as i64 + (p.z.abs() + 0.5) as i64;
        match self.other_colour {
            Some(other) if square % 2 != 0 => other,
            _ => self.base_colour,
        }
    }
}

fn add_colours(a: Colour, scale: f64, b: Colour) -> Colour {
    (a.0 + scale * b.0, a.1 + scale * b.1, a.2 + scale * b.2)
}

struct Scene {
    objects: Vec<(Shape, Surface)>,
    lights: Vec<Vec3>,
    position: Vec3,
    looking_at: Vec3,
    field_of_view: f64,
}

impl Scene {
    fn render(&self, canvas: &mut Canvas) {
        let fov_radians = PI * (self.field_of_view / 2.0) / 180.0;
        let half_width = fov_radians.tan();
        let half_height = 0.75 * half_width;
        let pixel_width = half_width * 2.0 / (canvas.width - 1) as f64;
        let pixel_height = half_height * 2.0 / (canvas.height - 1) as f64;

        let eye = Ray::new(self.position, self.looking_at - self.position);
        let vp_right = eye.vector.cross(vec3(0.0, 1.0, 0.0)).normalized();
        let vp_up = vp_right.cross(eye.vector).normalized();

        for y in 0..canvas.height {
            for x in 0..canvas.width {
                let xcomp = vp_right * (x as f64 * pixel_width - half_width);
                let ycomp = vp_up * (y as f64 * pixel_height - half_height);
                let ray = Ray::new(eye.point, eye.vector + xcomp + ycomp);
                canvas.plot(x, y, self.ray_colour(ray, 0));
            }
        }
    }

    fn ray_colour(&self, ray: Ray, depth: u32) -> Colour {
        if depth > 3 {
            return (0.0, 0.0, 0.0);
        }
        let mut first: Option<(&(Shape, Surface), f64)> = None;
        for object in &self.objects {
            if let Some(t) = object.0.intersection_time(ray)
                && t > -EPSILON
                && first.is_none_or(|(_, best)| t < best)
            {
                first = Some((object, t));
            }
        }
        match first {
            None => (0.0, 0.0, 0.0),
            Some(((shape, surface), t)) => {
                let p = ray.point_at(t);
                self.colour_at(surface, ray, p, shape.normal_at(p), depth + 1)
            }
        }
    }

    fn light_is_visible(&self, light: Vec3, p: Vec3) -> bool {
        let ray = Ray::new(p, light - p);
        self.objects
            .iter()
            .all(|(shape, _)| !shape.intersection_time(ray).is_some_and(|t| t > EPSILON))
    }

    fn colour_at(&self, surface: &Surface, ray: Ray, p: Vec3, normal: Vec3, depth: u32) -> Colour {
        let b = surface.base_colour_at(p);
        let mut c = (0.0, 0.0, 0.0);
        if surface.specular > 0.0 {
            let reflected = self.ray_colour(Ray::new(p, ray.vector.reflect_through(normal)), depth);
            c = add_colours(c, surface.specular, reflected);
        }
        if surface.lambert > 0.0 {
            let mut lambert_amount = 0.0;
            for &light in &self.lights {
                if self.light_is_visible(light, p) {
                    let contribution = (light - p).normalized().dot(normal);
                    if contribution > 0.0 {
                        lambert_amount += contribution;
                    }
                }
            }
            c = add_colours(c, surface.lambert * lambert_amount.min(1.0), b);
        }
        if surface.ambient() > 0.0 {
            c = add_colours(c, surface.ambient(), b);
        }
        c
    }
}

struct Canvas {
    bytes: Vec<u8>,
    width: usize,
    height: usize,
}

impl Canvas {
    fn new(width: usize, height: usize) -> Canvas {
        let mut bytes = vec![0; width * height * 3];
        for [_, _, blue] in bytes.as_chunks_mut::<3>().0 {
            *blue = 255;
        }
        Canvas {
            bytes,
            width,
            height,
        }
    }

    fn plot(&mut self, x: usize, y: usize, (r, g, b): Colour) {
        let i = ((self.height - y - 1) * self.width + x) * 3;
        for (byte, value) in self.bytes[i..i + 3].iter_mut().zip([r, g, b]) {
            *byte = (value * 255.0) as u8;
        }
    }

    fn write_ppm(&self, path: &str) -> std::io::Result<()> {
        let mut file = format!("P6 {} {} 255\n", self.width, self.height).into_bytes();
        file.extend_from_slice(&self.bytes);
        std::fs::write(path, file)
    }
}

fn scene() -> Scene {
    let mut objects = vec![(
        Shape::Sphere {
            centre: vec3(1.0, 3.0, -10.0),
            radius: 2.0,
        },
        Surface::simple((1.0, 1.0, 0.0)),
    )];
    for y in 0..6 {
        let y = y as f64;
        objects.push((
            Shape::Sphere {
                centre: vec3(-3.0 - y * 0.4, 2.3, -5.0),
                radius: 0.4,
            },
            Surface::simple((y / 6.0, 1.0 - y / 6.0, 0.5)),
        ));
    }
    objects.push((
        Shape::Halfspace {
            normal: vec3(0.0, 1.0, 0.0).normalized(),
        },
        Surface::checkerboard(),
    ));
    Scene {
        objects,
        lights: vec![vec3(30.0, 30.0, 10.0), vec3(-10.0, 100.0, 30.0)],
        position: vec3(0.0, 1.8, 10.0),
        looking_at: vec3(0.0, 3.0, 0.0),
        field_of_view: 45.0,
    }
}

fn main() -> std::io::Result<()> {
    let runs: usize = std::env::args()
        .nth(1)
        .and_then(|arg| arg.parse().ok())
        .unwrap_or(1);
    for _ in 0..runs {
        let start = Instant::now();
        let mut canvas = Canvas::new(WIDTH, HEIGHT);
        scene().render(&mut canvas);
        eprintln!("loop {:?}", start.elapsed().as_secs_f64());
        canvas.write_ppm("raytrace.ppm")?;
    }
    let data = std::fs::read("raytrace.ppm")?;
    let sum: u64 = data.iter().map(|&byte| u64::from(byte)).sum();
    let weighted: u64 = data
        .iter()
        .enumerate()
        .map(|(i, &byte)| (i as u64 % 255 + 1) * u64::from(byte))
        .sum();
    println!("{} bytes, sum {sum}, weighted sum {weighted}", data.len());
    Ok(())
}
