// Written by hand: the Rust that Cartable must emit for main.race.

//! k-nucleotide of the Computer Language Benchmarks Game (../benchmarksgame/knucleotide.python3),
//! ported line by line: it counts each piece of the sequence in a map whose keys are texts. The
//! program reads knucleotide-input.txt, where the Python reads its standard input, and its two
//! loops over the lines are one; `starts_with` tests the start of a line, where the Python slices
//! it, since a slice past the end of a text stops a Race program; `main` of the Python is
//! `knucleotide`, run as many times as asked; and gen_freq returns its count only, where the
//! Python also returns the map it received, which Race would copy. Under the revised BSD license
//! of ../benchmarksgame/LICENSE.

use race_std::{At, Failure};
use std::collections::HashMap;
use std::env;
use std::fs;
use std::time::Instant;

fn gen_freq(seq: &str, frame: i64, frequences: &mut HashMap<String, i64>) -> i64 {
    let ns = seq.chars().count() as i64 + 1 - frame;
    frequences.clear();
    for ii in 0..ns {
        let nucleo = race_std::slice(seq, ii..ii + frame);
        if frequences.contains_key(nucleo) {
            *frequences.entry(nucleo.to_string()).or_default() += 1;
        } else {
            frequences.insert(nucleo.to_string(), 1);
        }
    }
    ns
}

fn sort_seq(seq: &str, length: i64, frequences: &mut HashMap<String, i64>) {
    let n = gen_freq(seq, length, frequences);

    let mut l: Vec<(&String, &i64)> = frequences.iter().collect();
    l.sort_by(|a, b| (a.1, a.0).cmp(&(b.1, b.0)));
    l.reverse();

    println!(
        "{}",
        l.iter()
            .map(|st_fr| format!("{} {:.3}", st_fr.0, 100.0 * (*st_fr.1 as f64) / (n as f64)))
            .collect::<Vec<String>>()
            .join("\n")
    );
    println!();
}

fn find_seq(seq: &str, s: &str, frequences: &mut HashMap<String, i64>) {
    gen_freq(seq, s.chars().count() as i64, frequences);
    println!("{}\t{s}", frequences.get(s).copied().unwrap_or(0));
}

fn knucleotide() -> Result<(), Failure> {
    let mut frequences: HashMap<String, i64> = HashMap::new();
    let content = fs::read_to_string("knucleotide-input.txt").at("knucleotide (main.race:39)")?;
    let mut reading = false;
    let mut seq: Vec<&str> = Vec::new();
    for line in content.lines() {
        if !reading {
            reading = line.starts_with(">TH");
        } else if line.starts_with(">") || line.starts_with(";") {
            break;
        } else {
            seq.push(line);
        }
    }
    let sequence = seq.join("").to_uppercase();

    for nl in [1, 2] {
        sort_seq(&sequence, nl, &mut frequences);
    }

    for se in "GGT GGTA GGTATT GGTATTTTAATT GGTATTTTAATTTATAGT".split_whitespace() {
        find_seq(&sequence, se, &mut frequences);
    }
    Ok(())
}

fn main() {
    if let Err(err) = __race_main() {
        race_std::report(&err);
        std::process::exit(1);
    }
}

fn __race_main() -> Result<(), Failure> {
    let runs = env::args().skip(1).collect::<Vec<String>>()[0]
        .parse::<i64>()
        .unwrap_or(1);
    for _ in 0..runs {
        let start = Instant::now();
        knucleotide().at("main (main.race:61)")?;
        eprintln!("loop {:?}", start.elapsed().as_secs_f64());
    }
    Ok(())
}
