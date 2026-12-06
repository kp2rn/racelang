//! k-nucleotide of the Computer Language Benchmarks Game (../benchmarksgame/knucleotide.python3), as a Rust developer
//! writes it: the sequence in bytes, each piece counted in a hash map whose keys are slices of the sequence, hashed
//! with FxHash, and the output written once per run. The same algorithm: every piece of each length is a key. Under
//! the revised BSD license of ../benchmarksgame/LICENSE.

use std::collections::HashMap;
use std::fmt::Write as _;
use std::hash::{BuildHasherDefault, Hasher};
use std::io::Write as _;
use std::time::Instant;

/// FxHash, the hasher of rustc: a rotation, an exclusive or and a multiplication for each word of the key.
#[derive(Default)]
struct FxHasher(u64);

impl FxHasher {
    fn add(&mut self, word: u64) {
        self.0 = (self.0.rotate_left(5) ^ word).wrapping_mul(0x51_7c_c1_b7_27_22_0a_95);
    }
}

impl Hasher for FxHasher {
    fn finish(&self) -> u64 {
        self.0
    }

    fn write(&mut self, bytes: &[u8]) {
        for chunk in bytes.chunks(8) {
            let mut word = [0; 8];
            word[..chunk.len()].copy_from_slice(chunk);
            self.add(u64::from_le_bytes(word));
        }
    }

    fn write_usize(&mut self, length: usize) {
        self.add(length as u64);
    }
}

type Counts<'a> = HashMap<&'a [u8], u32, BuildHasherDefault<FxHasher>>;

/// Counts the pieces of `frame` bytes, and gives how many there are.
fn count<'a>(sequence: &'a [u8], frame: usize, counts: &mut Counts<'a>) -> usize {
    counts.clear();
    for piece in sequence.windows(frame) {
        *counts.entry(piece).or_insert(0) += 1;
    }
    sequence.len() + 1 - frame
}

fn knucleotide(output: &mut String) {
    let input = std::fs::read("knucleotide-input.txt").expect("knucleotide-input.txt can be read");
    let mut lines = input.split(|&byte| byte == b'\n');
    lines.by_ref().find(|line| line.starts_with(b">TH"));
    let mut sequence = Vec::new();
    for line in lines.take_while(|line| !line.starts_with(b">") && !line.starts_with(b";")) {
        sequence.extend(line.iter().map(u8::to_ascii_uppercase));
    }

    let mut counts = Counts::default();
    for frame in [1, 2] {
        let total = count(&sequence, frame, &mut counts);
        let mut sorted: Vec<(&[u8], u32)> = counts.iter().map(|(&piece, &n)| (piece, n)).collect();
        sorted.sort_unstable_by(|a, b| (b.1, b.0).cmp(&(a.1, a.0)));
        for (piece, n) in sorted {
            let piece = std::str::from_utf8(piece).expect("the sequence is ASCII");
            writeln!(output, "{piece} {:.3}", 100.0 * f64::from(n) / total as f64)
                .expect("a String takes any text");
        }
        output.push('\n');
    }
    for code in [
        "GGT",
        "GGTA",
        "GGTATT",
        "GGTATTTTAATT",
        "GGTATTTTAATTTATAGT",
    ] {
        count(&sequence, code.len(), &mut counts);
        let n = counts.get(code.as_bytes()).copied().unwrap_or(0);
        writeln!(output, "{n}\t{code}").expect("a String takes any text");
    }
}

fn main() {
    let runs: usize = std::env::args()
        .nth(1)
        .and_then(|arg| arg.parse().ok())
        .unwrap_or(1);
    let mut stdout = std::io::stdout().lock();
    for _ in 0..runs {
        let start = Instant::now();
        let mut output = String::new();
        knucleotide(&mut output);
        stdout
            .write_all(output.as_bytes())
            .expect("the output can be written");
        stdout.flush().expect("the output can be written");
        eprintln!("loop {:?}", start.elapsed().as_secs_f64());
    }
}
