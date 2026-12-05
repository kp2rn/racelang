//! The pandas demo, examples/28-pandas-best-trade, as a Rust developer writes it: the same double loop, on prices
//! read from the CSV file without Python.

use std::time::Instant;

fn best_trade(prices: &[f64]) -> f64 {
    let mut best = 0.0_f64;
    for (i, &buy) in prices.iter().enumerate() {
        for &sell in &prices[i + 1..] {
            best = best.max(sell - buy);
        }
    }
    best
}

fn main() {
    let runs: usize = std::env::args()
        .nth(1)
        .and_then(|arg| arg.parse().ok())
        .unwrap_or(1);
    let text = std::fs::read_to_string("trades.csv").expect("trades.csv can be read");
    let prices: Vec<f64> = text
        .lines()
        .skip(1)
        .map(|line| {
            let price = line.split(',').nth(1).expect("each line has a price");
            price.parse().expect("each price is a number")
        })
        .collect();

    let mut best = 0.0;
    for _ in 0..runs {
        let start = Instant::now();
        best = best_trade(&prices);
        eprintln!("loop {:?}", start.elapsed().as_secs_f64());
    }

    println!("Best trade: {best:?}");
}
