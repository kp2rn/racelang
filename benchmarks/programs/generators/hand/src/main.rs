//! generators of pyperformance (../pyperformance/bm_generators), as a Rust developer writes it: the same binary tree,
//! walked in the same order by an iterator that keeps the path to the next value on a stack, since Rust has no
//! generators. Under the MIT license of ../pyperformance/COPYING, as pyperformance distributes it.

use std::time::Instant;

struct Tree {
    left: Option<Box<Tree>>,
    value: i64,
    right: Option<Box<Tree>>,
}

impl Tree {
    fn iter(&self) -> InOrder<'_> {
        let mut walk = InOrder { stack: Vec::new() };
        walk.descend(self);
        walk
    }
}

/// The values of a tree in order: the stack holds the nodes whose left side is walked and whose value is not given yet.
struct InOrder<'a> {
    stack: Vec<&'a Tree>,
}

impl<'a> InOrder<'a> {
    fn descend(&mut self, mut node: &'a Tree) {
        loop {
            self.stack.push(node);
            match &node.left {
                Some(left) => node = left,
                None => break,
            }
        }
    }
}

impl Iterator for InOrder<'_> {
    type Item = i64;

    fn next(&mut self) -> Option<i64> {
        let node = self.stack.pop()?;
        if let Some(right) = &node.right {
            self.descend(right);
        }
        Some(node.value)
    }
}

/// The tree of the values of `start..stop`: the middle one at the root, each half below it.
fn tree(start: i64, stop: i64) -> Option<Box<Tree>> {
    let n = stop - start;
    if n == 0 {
        return None;
    }
    let i = n / 2;
    Some(Box::new(Tree {
        left: tree(start, start + i),
        value: start + i,
        right: tree(start + i + 1, stop),
    }))
}

fn bench_generators(loops: usize) -> f64 {
    let root = tree(0, 100_000).expect("the range is not empty");
    let start = Instant::now();
    for _ in 0..loops {
        for _ in root.iter() {}
    }
    start.elapsed().as_secs_f64()
}

fn main() {
    let runs: usize = std::env::args()
        .nth(1)
        .and_then(|arg| arg.parse().ok())
        .unwrap_or(1);
    for _ in 0..runs {
        eprintln!("loop {:?}", bench_generators(1));
    }
    let root = tree(0, 100_000).expect("the range is not empty");
    let (count, total) = root
        .iter()
        .fold((0, 0), |(count, total), value| (count + 1, total + value));
    println!("{count} values, sum {total}");
}
