// Written by hand: the Rust that Cartable must emit for main.race.

//! generators of pyperformance (../pyperformance/bm_generators), ported line by line: a binary
//! tree that recursive generators walk. Race has no `yield from`: a `for` that yields each value of
//! a subtree takes its place. `tree` takes the two bounds of its range, since Race does not slice a
//! range, and bench_generators leaves out its check of a tree of ten values: main counts and adds
//! the values of a walk instead. Under the MIT license of ../pyperformance/COPYING, as pyperformance
//! distributes it.

use std::env;
use std::time::Instant;

#[derive(Debug, Clone)]
struct Tree {
    left: Option<Box<Tree>>,
    value: i64,
    right: Option<Box<Tree>>,
}

impl Tree {
    fn iter(&self) -> TreeIter<'_> {
        TreeIter {
            tree: self,
            __iter0: None,
            __iter1: None,
            state: 0,
        }
    }
}

impl<'a> IntoIterator for &'a Tree {
    type Item = i64;
    type IntoIter = TreeIter<'a>;

    fn into_iter(self) -> TreeIter<'a> {
        self.iter()
    }
}

struct TreeIter<'a> {
    tree: &'a Tree,
    __iter0: Option<Box<dyn Iterator<Item = i64> + 'a>>,
    __iter1: Option<Box<dyn Iterator<Item = i64> + 'a>>,
    state: u8,
}

impl Iterator for TreeIter<'_> {
    type Item = i64;

    fn next(&mut self) -> Option<i64> {
        loop {
            match self.state {
                0 => {
                    if let Some(subtree) = &self.tree.left {
                        self.__iter0 = Some(Box::new(subtree.iter()));
                        self.state = 1;
                    } else {
                        self.state = 3;
                    }
                }
                1 => {
                    let Some(item) = self.__iter0.as_mut().and_then(|items| items.next()) else {
                        self.state = 3;
                        continue;
                    };
                    self.state = 2;
                    return Some(item);
                }
                2 => {
                    self.state = 1;
                }
                3 => {
                    self.state = 4;
                    return Some(self.tree.value);
                }
                4 => {
                    if let Some(subtree) = &self.tree.right {
                        self.__iter1 = Some(Box::new(subtree.iter()));
                        self.state = 5;
                    } else {
                        self.state = 7;
                    }
                }
                5 => {
                    let Some(item) = self.__iter1.as_mut().and_then(|items| items.next()) else {
                        self.state = 7;
                        continue;
                    };
                    self.state = 6;
                    return Some(item);
                }
                6 => {
                    self.state = 5;
                }
                _ => return None,
            }
        }
    }
}

fn tree(start: i64, stop: i64) -> Option<Tree> {
    let n = stop - start;
    if n == 0 {
        return None;
    }
    let i = n / 2;
    Some(Tree {
        left: tree(start, start + i).map(Box::new),
        value: start + i,
        right: tree(start + i + 1, stop).map(Box::new),
    })
}

fn bench_generators(loops: i64) -> f64 {
    let root = tree(0, 100000);
    let start = Instant::now();
    for _ in 0..loops {
        if let Some(iterable) = &root {
            for _ in iterable {}
        }
    }
    start.elapsed().as_secs_f64()
}

fn main() {
    let runs = env::args().skip(1).collect::<Vec<String>>()[0]
        .parse::<i64>()
        .unwrap_or(1);
    for _ in 0..runs {
        eprintln!("loop {:?}", bench_generators(1));
    }
    let mut count = 0;
    let mut total = 0;
    if let Some(root) = tree(0, 100000) {
        for value in &root {
            count += 1;
            total += value;
        }
    }
    println!("{count} values, sum {total}");
}
