// Written by hand: the Rust that the compiler must emit for main.race.

//! The pandas demo, examples/28-pandas-best-trade/main.race, timed as every version is: pandas
//! reads the CSV, the double loop runs as native code.

use pyo3::prelude::*;
use race_std::{At, Failure};
use std::env;
use std::time::Instant;

fn main() {
    Python::attach(|py| {
        if let Err(err) = __race_main(py) {
            race_std::report(&err);
            std::process::exit(1);
        }
    });
}

fn __race_main(py: Python<'_>) -> Result<(), Failure> {
    let pd = py.import("pandas").at("use pandas (main.race:4)")?;
    let runs = env::args().skip(1).collect::<Vec<String>>()[0]
        .parse::<i64>()
        .unwrap_or(1);
    let prices: Vec<f64> = pd
        .call_method1("read_csv", ("trades.csv",))
        .at("main (main.race:10)")?
        .get_item("price")
        .at("main (main.race:10)")?
        .call_method0("to_list")
        .at("main (main.race:10)")?
        .extract()
        .at("main (main.race:10)")?;

    let mut best: f64 = 0.0;
    for _ in 0..runs {
        let start = Instant::now();
        best = 0.0;
        for i in 0..prices.len() {
            for j in i + 1..prices.len() {
                best = best.max(prices[j] - prices[i]);
            }
        }
        eprintln!("loop {:?}", start.elapsed().as_secs_f64());
    }

    println!("Best trade: {best:?}");
    Ok(())
}
