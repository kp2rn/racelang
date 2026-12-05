// Written by hand: the Rust that the compiler must emit for main.race.

//! raytrace of pyperformance (../pyperformance/bm_raytrace), ported line by line: a simple
//! raytracer, copyright Callum and Tony Garnock-Jones, 2008, under the MIT license (its text is in
//! ../pyperformance/COPYING). Vectors and
//! points are structs with methods for their operators; the members that the program never uses
//! are left out. Two changes keep one object in one place: the depth of a ray is an argument,
//! where the Python counts it in the scene, and an intersection holds the position of its object.

use race_std::{At, Failure};
use std::env;
use std::f64::consts::PI;
use std::fmt;
use std::fs;
use std::time::Instant;

const WIDTH: i64 = 200;
const HEIGHT: i64 = 200;
const EPSILON: f64 = 0.00001;

#[derive(Debug, Clone, Copy, PartialEq)]
struct Vector {
    x: f64,
    y: f64,
    z: f64,
}

impl Vector {
    fn magnitude(self) -> f64 {
        self.dot(self).sqrt()
    }

    fn add(self, other: Vector) -> Vector {
        Vector {
            x: self.x + other.x,
            y: self.y + other.y,
            z: self.z + other.z,
        }
    }

    fn sub(self, other: Vector) -> Vector {
        Vector {
            x: self.x - other.x,
            y: self.y - other.y,
            z: self.z - other.z,
        }
    }

    fn scale(self, factor: f64) -> Vector {
        Vector {
            x: factor * self.x,
            y: factor * self.y,
            z: factor * self.z,
        }
    }

    fn dot(self, other: Vector) -> f64 {
        (self.x * other.x) + (self.y * other.y) + (self.z * other.z)
    }

    fn cross(self, other: Vector) -> Vector {
        Vector {
            x: self.y * other.z - self.z * other.y,
            y: self.z * other.x - self.x * other.z,
            z: self.x * other.y - self.y * other.x,
        }
    }

    fn normalized(self) -> Vector {
        self.scale(1.0 / self.magnitude())
    }

    fn reflect_through(self, normal: Vector) -> Vector {
        let d = normal.scale(self.dot(normal));
        self.sub(d.scale(2.0))
    }
}

#[derive(Debug, Clone, Copy, PartialEq)]
struct Point {
    x: f64,
    y: f64,
    z: f64,
}

impl Point {
    fn add(self, other: Vector) -> Point {
        Point {
            x: self.x + other.x,
            y: self.y + other.y,
            z: self.z + other.z,
        }
    }

    fn sub(self, other: Point) -> Vector {
        Vector {
            x: self.x - other.x,
            y: self.y - other.y,
            z: self.z - other.z,
        }
    }
}

trait SceneObject: fmt::Debug {
    fn intersection_time(&self, ray: Ray) -> Option<f64>;
    fn normal_at(&self, p: Point) -> Vector;
}

#[derive(Debug, Clone)]
struct Sphere {
    centre: Point,
    radius: f64,
}

impl SceneObject for Sphere {
    fn intersection_time(&self, ray: Ray) -> Option<f64> {
        let cp = self.centre.sub(ray.point);
        let v = cp.dot(ray.vector);
        let discriminant = (self.radius * self.radius) - (cp.dot(cp) - v * v);
        if discriminant < 0.0 {
            return None;
        }
        Some(v - discriminant.sqrt())
    }

    fn normal_at(&self, p: Point) -> Vector {
        p.sub(self.centre).normalized()
    }
}

/// The point of the Python class is never read: only the normal is kept.
#[derive(Debug, Clone)]
struct Halfspace {
    normal: Vector,
}

impl Halfspace {
    fn new(normal: Vector) -> Halfspace {
        Halfspace {
            normal: normal.normalized(),
        }
    }
}

impl SceneObject for Halfspace {
    fn intersection_time(&self, ray: Ray) -> Option<f64> {
        let v = ray.vector.dot(self.normal);
        if v != 0.0 {
            return Some(1.0 / -v);
        }
        None
    }

    fn normal_at(&self, _: Point) -> Vector {
        self.normal
    }
}

#[derive(Debug, Clone, Copy, PartialEq)]
struct Ray {
    point: Point,
    vector: Vector,
}

impl Ray {
    fn new(point: Point, vector: Vector) -> Ray {
        Ray {
            point,
            vector: vector.normalized(),
        }
    }

    fn point_at_time(self, t: f64) -> Point {
        self.point.add(self.vector.scale(t))
    }
}

#[derive(Debug, Clone)]
struct Canvas {
    bytes: Vec<u8>,
    width: i64,
    height: i64,
}

impl Canvas {
    fn new(width: i64, height: i64) -> Canvas {
        let mut canvas = Canvas {
            bytes: vec![0; (width * height * 3) as usize],
            width,
            height,
        };
        for i in 0..width * height {
            canvas.bytes[(i * 3 + 2) as usize] = 255;
        }
        canvas
    }

    fn plot(&mut self, x: i64, y: i64, r: f64, g: f64, b: f64) {
        let i = ((self.height - y - 1) * self.width + x) * 3;
        *race_std::item_mut(&mut self.bytes, i) = 0_i64.max(255_i64.min((r * 255.0) as i64)) as u8;
        *race_std::item_mut(&mut self.bytes, i + 1) =
            0_i64.max(255_i64.min((g * 255.0) as i64)) as u8;
        *race_std::item_mut(&mut self.bytes, i + 2) =
            0_i64.max(255_i64.min((b * 255.0) as i64)) as u8;
    }

    fn write_ppm(&self, filename: &str) -> Result<(), Failure> {
        let header = format!("P6 {} {} 255\n", self.width, self.height);
        fs::write(filename, [&header.as_bytes()[..], &self.bytes[..]].concat())
            .at("Canvas.write_ppm (main.race:124)")?;
        Ok(())
    }
}

/// The intersection that comes first: the position of its object and its time.
fn first_intersection(intersections: &[(i64, Option<f64>)]) -> Option<(i64, f64)> {
    let mut result: Option<(i64, f64)> = None;
    for &(position, candidate_t) in intersections {
        if let Some(t) = candidate_t
            && t > -EPSILON
        {
            match result {
                None => result = Some((position, t)),
                Some((_, result_t)) if t < result_t => result = Some((position, t)),
                _ => {}
            }
        }
    }
    result
}

#[derive(Debug)]
struct Scene {
    objects: Vec<(Box<dyn SceneObject>, Box<dyn Surface>)>,
    light_points: Vec<Point>,
    position: Point,
    looking_at: Point,
    field_of_view: i64,
}

impl Scene {
    fn look_at(&mut self, p: Point) {
        self.looking_at = p;
    }

    fn add_object(&mut self, object: Box<dyn SceneObject>, surface: Box<dyn Surface>) {
        self.objects.push((object, surface));
    }

    fn add_light(&mut self, p: Point) {
        self.light_points.push(p);
    }

    fn render(&self, canvas: &mut Canvas) {
        let fov_radians = PI * (self.field_of_view as f64 / 2.0) / 180.0;
        let half_width = fov_radians.tan();
        let half_height = 0.75 * half_width;
        let width = half_width * 2.0;
        let height = half_height * 2.0;
        let pixel_width = width / (canvas.width - 1) as f64;
        let pixel_height = height / (canvas.height - 1) as f64;

        let eye = Ray::new(self.position, self.looking_at.sub(self.position));
        let vp_right = eye
            .vector
            .cross(Vector {
                x: 0.0,
                y: 1.0,
                z: 0.0,
            })
            .normalized();
        let vp_up = vp_right.cross(eye.vector).normalized();

        for y in 0..canvas.height {
            for x in 0..canvas.width {
                let xcomp = vp_right.scale(x as f64 * pixel_width - half_width);
                let ycomp = vp_up.scale(y as f64 * pixel_height - half_height);
                let ray = Ray::new(eye.point, eye.vector.add(xcomp).add(ycomp));
                let colour = self.ray_colour(ray, 0);
                canvas.plot(x, y, colour.0, colour.1, colour.2);
            }
        }
    }

    fn ray_colour(&self, ray: Ray, depth: i64) -> (f64, f64, f64) {
        if depth > 3 {
            return (0.0, 0.0, 0.0);
        }
        let intersections: Vec<(i64, Option<f64>)> = self
            .objects
            .iter()
            .enumerate()
            .map(|(position, pair)| (position as i64, pair.0.intersection_time(ray)))
            .collect();
        match first_intersection(&intersections) {
            None => (0.0, 0.0, 0.0),
            Some((position, t)) => {
                let p = ray.point_at_time(t);
                race_std::item(&self.objects, position).1.colour_at(
                    self,
                    ray,
                    p,
                    race_std::item(&self.objects, position).0.normal_at(p),
                    depth + 1,
                )
            }
        }
    }

    fn light_is_visible(&self, l: Point, p: Point) -> bool {
        for (o, _) in &self.objects {
            let t = o.intersection_time(Ray::new(p, l.sub(p)));
            if let Some(time) = t
                && time > EPSILON
            {
                return false;
            }
        }
        true
    }

    fn visible_lights(&self, p: Point) -> Vec<Point> {
        let mut result: Vec<Point> = Vec::new();
        for &l in &self.light_points {
            if self.light_is_visible(l, p) {
                result.push(l);
            }
        }
        result
    }
}

fn add_colours(a: (f64, f64, f64), scale: f64, b: (f64, f64, f64)) -> (f64, f64, f64) {
    (a.0 + scale * b.0, a.1 + scale * b.1, a.2 + scale * b.2)
}

trait Surface: fmt::Debug {
    fn specular_coefficient(&self) -> f64;
    fn lambert_coefficient(&self) -> f64;
    fn ambient_coefficient(&self) -> f64;

    fn base_colour_at(&self, p: Point) -> (f64, f64, f64);

    fn colour_at(
        &self,
        scene: &Scene,
        ray: Ray,
        p: Point,
        normal: Vector,
        depth: i64,
    ) -> (f64, f64, f64) {
        let b = self.base_colour_at(p);

        let mut c = (0.0, 0.0, 0.0);
        if self.specular_coefficient() > 0.0 {
            let reflected_ray = Ray::new(p, ray.vector.reflect_through(normal));
            let reflected_colour = scene.ray_colour(reflected_ray, depth);
            c = add_colours(c, self.specular_coefficient(), reflected_colour);
        }

        if self.lambert_coefficient() > 0.0 {
            let mut lambert_amount: f64 = 0.0;
            for light_point in scene.visible_lights(p) {
                let contribution = light_point.sub(p).normalized().dot(normal);
                if contribution > 0.0 {
                    lambert_amount += contribution;
                }
            }
            lambert_amount = 1.0_f64.min(lambert_amount);
            c = add_colours(c, self.lambert_coefficient() * lambert_amount, b);
        }

        if self.ambient_coefficient() > 0.0 {
            c = add_colours(c, self.ambient_coefficient(), b);
        }

        c
    }
}

#[derive(Debug, Clone)]
struct SimpleSurface {
    base_colour: (f64, f64, f64),
    specular_coefficient: f64,
    lambert_coefficient: f64,
}

impl SimpleSurface {
    fn ambient_coefficient(&self) -> f64 {
        1.0 - self.specular_coefficient - self.lambert_coefficient
    }
}

impl Surface for SimpleSurface {
    fn specular_coefficient(&self) -> f64 {
        self.specular_coefficient
    }

    fn lambert_coefficient(&self) -> f64 {
        self.lambert_coefficient
    }

    fn ambient_coefficient(&self) -> f64 {
        SimpleSurface::ambient_coefficient(self)
    }

    fn base_colour_at(&self, _: Point) -> (f64, f64, f64) {
        self.base_colour
    }
}

#[derive(Debug, Clone)]
struct CheckerboardSurface {
    base_colour: (f64, f64, f64),
    specular_coefficient: f64,
    lambert_coefficient: f64,
    other_colour: (f64, f64, f64),
    check_size: f64,
}

impl CheckerboardSurface {
    fn ambient_coefficient(&self) -> f64 {
        1.0 - self.specular_coefficient - self.lambert_coefficient
    }
}

impl Surface for CheckerboardSurface {
    fn specular_coefficient(&self) -> f64 {
        self.specular_coefficient
    }

    fn lambert_coefficient(&self) -> f64 {
        self.lambert_coefficient
    }

    fn ambient_coefficient(&self) -> f64 {
        CheckerboardSurface::ambient_coefficient(self)
    }

    fn base_colour_at(&self, p: Point) -> (f64, f64, f64) {
        let v = p.sub(Point {
            x: 0.0,
            y: 0.0,
            z: 0.0,
        });
        v.scale(1.0 / self.check_size);
        if ((v.x.abs() + 0.5) as i64 + (v.y.abs() + 0.5) as i64 + (v.z.abs() + 0.5) as i64) % 2 != 0
        {
            return self.other_colour;
        }
        self.base_colour
    }
}

fn bench_raytrace(loops: i64, width: i64, height: i64, filename: &str) -> Result<f64, Failure> {
    let mut canvas = Canvas::new(width, height);
    let start = Instant::now();

    for _ in 0..loops {
        canvas = Canvas::new(width, height);
        let mut s = Scene {
            objects: Vec::new(),
            light_points: Vec::new(),
            position: Point {
                x: 0.0,
                y: 1.8,
                z: 10.0,
            },
            looking_at: Point {
                x: 0.0,
                y: 0.0,
                z: 0.0,
            },
            field_of_view: 45,
        };
        s.add_light(Point {
            x: 30.0,
            y: 30.0,
            z: 10.0,
        });
        s.add_light(Point {
            x: -10.0,
            y: 100.0,
            z: 30.0,
        });
        s.look_at(Point {
            x: 0.0,
            y: 3.0,
            z: 0.0,
        });
        s.add_object(
            Box::new(Sphere {
                centre: Point {
                    x: 1.0,
                    y: 3.0,
                    z: -10.0,
                },
                radius: 2.0,
            }),
            Box::new(SimpleSurface {
                base_colour: (1.0, 1.0, 0.0),
                specular_coefficient: 0.2,
                lambert_coefficient: 0.6,
            }),
        );
        for y in 0_i64..6 {
            s.add_object(
                Box::new(Sphere {
                    centre: Point {
                        x: -3.0 - y as f64 * 0.4,
                        y: 2.3,
                        z: -5.0,
                    },
                    radius: 0.4,
                }),
                Box::new(SimpleSurface {
                    base_colour: (y as f64 / 6.0, 1.0 - y as f64 / 6.0, 0.5),
                    specular_coefficient: 0.2,
                    lambert_coefficient: 0.6,
                }),
            );
        }
        s.add_object(
            Box::new(Halfspace::new(Vector {
                x: 0.0,
                y: 1.0,
                z: 0.0,
            })),
            Box::new(CheckerboardSurface {
                base_colour: (1.0, 1.0, 1.0),
                specular_coefficient: 0.2,
                lambert_coefficient: 0.6,
                other_colour: (0.0, 0.0, 0.0),
                check_size: 1.0,
            }),
        );
        s.render(&mut canvas);
    }

    let dt = start.elapsed().as_secs_f64();

    if !filename.is_empty() {
        canvas
            .write_ppm(filename)
            .at("bench_raytrace (main.race:279)")?;
    }
    Ok(dt)
}

fn main() {
    if let Err(err) = __race_main() {
        race_std::report(&err);
        std::process::exit(1);
    }
}

fn __race_main() -> Result<(), Failure> {
    assert!(
        Vector {
            x: 1.0,
            y: 0.0,
            z: 0.0
        }
        .reflect_through(Vector {
            x: 0.0,
            y: 1.0,
            z: 0.0
        }) == Vector {
            x: 1.0,
            y: 0.0,
            z: 0.0
        }
    );
    assert!(
        Vector {
            x: -1.0,
            y: -1.0,
            z: 0.0
        }
        .reflect_through(Vector {
            x: 0.0,
            y: 1.0,
            z: 0.0
        }) == Vector {
            x: -1.0,
            y: 1.0,
            z: 0.0
        }
    );
    let runs = env::args().skip(1).collect::<Vec<String>>()[0]
        .parse::<i64>()
        .unwrap_or(1);
    for _ in 0..runs {
        let seconds =
            bench_raytrace(1, WIDTH, HEIGHT, "raytrace.ppm").at("main (main.race:287)")?;
        eprintln!("loop {seconds:?}");
    }
    let data = fs::read("raytrace.ppm").at("main (main.race:289)")?;
    let mut total: i64 = 0;
    let mut weighted: i64 = 0;
    for (i, &byte) in data.iter().enumerate() {
        total += byte as i64;
        weighted += (i as i64 % 255 + 1) * byte as i64;
    }
    println!("{} bytes, sum {total}, weighted sum {weighted}", data.len());
    Ok(())
}
