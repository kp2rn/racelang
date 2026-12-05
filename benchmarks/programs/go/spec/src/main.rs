// Written by hand: the Rust that the compiler must emit for main.race.

//! go of pyperformance (../pyperformance/bm_go), ported line by line: a Go player that searches with
//! UCT and random playouts. Race keeps an object in one place, where the Python links squares, nodes
//! and boards to each other: a square is its position on its board, a node its position in the
//! list of its tree, and the methods that change a square are methods of the board. The globals
//! TIMESTAMP and MOVES are a `Clock`, and the generator of the module random is written here, as
//! CPython's, so that every version makes the same choices. What the program never runs is left
//! out: `__repr__`, `check` and the commented code. Under the MIT license of ../pyperformance/COPYING,
//! as pyperformance distributes it.

use std::collections::HashSet;
use std::env;
use std::time::Instant;

const SIZE: i64 = 9;
const GAMES: i64 = 200;
const KOMI: f64 = 7.5;
const EMPTY: i64 = 0;
const WHITE: i64 = 1;
const BLACK: i64 = 2;
const PASS: i64 = -1;
const MAXMOVES: i64 = SIZE * SIZE * 3;
const NO_NODE: i64 = -1;
const CALLS: i64 = 4;
const N: i64 = 624;
const M: i64 = 397;
const MATRIX_A: i64 = 0x9908B0DF;
const UPPER_MASK: i64 = 0x80000000;
const LOWER_MASK: i64 = 0x7FFFFFFF;
const MASK_32: i64 = 0xFFFFFFFF;

/// The functions of the module random that the program calls, on the generator of CPython.
#[derive(Debug, Clone)]
struct Random {
    mt: Vec<i64>,
    index: i64,
}

impl Random {
    /// random.seed(n), for a seed below 2 ** 32: init_by_array with the key [n].
    fn seed(&mut self, n: i64) {
        self.mt[0] = 19650218;
        for i in 1..N {
            self.mt[i as usize] =
                (1812433253 * (self.mt[(i - 1) as usize] ^ (self.mt[(i - 1) as usize] >> 30)) + i)
                    & MASK_32;
        }
        self.index = N;
        let mut i: i64 = 1;
        for _ in 0..N {
            self.mt[i as usize] = ((self.mt[i as usize]
                ^ ((*race_std::item(&self.mt, i - 1) ^ (*race_std::item(&self.mt, i - 1) >> 30))
                    * 1664525))
                + n)
                & MASK_32;
            i += 1;
            if i >= N {
                self.mt[0] = self.mt[(N - 1) as usize];
                i = 1;
            }
        }
        for _ in 0..N - 1 {
            self.mt[i as usize] = ((self.mt[i as usize]
                ^ ((*race_std::item(&self.mt, i - 1) ^ (*race_std::item(&self.mt, i - 1) >> 30))
                    * 1566083941))
                - i)
                & MASK_32;
            i += 1;
            if i >= N {
                self.mt[0] = self.mt[(N - 1) as usize];
                i = 1;
            }
        }
        self.mt[0] = 0x80000000;
    }

    fn genrand_uint32(&mut self) -> i64 {
        if self.index >= N {
            for kk in 0..N - M {
                let y =
                    (self.mt[kk as usize] & UPPER_MASK) | (self.mt[(kk + 1) as usize] & LOWER_MASK);
                self.mt[kk as usize] =
                    self.mt[(kk + M) as usize] ^ (y >> 1) ^ (if y & 1 == 1 { MATRIX_A } else { 0 });
            }
            for kk in N - M..N - 1 {
                let y =
                    (self.mt[kk as usize] & UPPER_MASK) | (self.mt[(kk + 1) as usize] & LOWER_MASK);
                self.mt[kk as usize] = *race_std::item(&self.mt, kk + M - N)
                    ^ (y >> 1)
                    ^ (if y & 1 == 1 { MATRIX_A } else { 0 });
            }
            let y = (self.mt[(N - 1) as usize] & UPPER_MASK) | (self.mt[0] & LOWER_MASK);
            self.mt[(N - 1) as usize] =
                self.mt[(M - 1) as usize] ^ (y >> 1) ^ (if y & 1 == 1 { MATRIX_A } else { 0 });
            self.index = 0;
        }
        let mut y = self.mt[self.index as usize];
        self.index += 1;
        y ^= y >> 11;
        y ^= (y << 7) & 0x9D2C5680;
        y ^= (y << 15) & 0xEFC60000;
        y ^= y >> 18;
        y
    }

    /// random.random()
    fn random(&mut self) -> f64 {
        let a = self.genrand_uint32() >> 5;
        let b = self.genrand_uint32() >> 6;
        (a as f64 * 67108864.0 + b as f64) * (1.0 / 9007199254740992.0)
    }

    /// random.getrandbits(k), for k up to 64.
    fn getrandbits(&mut self, k: i64) -> i64 {
        if k <= 32 {
            return self.genrand_uint32() >> (32 - k);
        }
        let low = self.genrand_uint32();
        let high = self.genrand_uint32() >> (64 - k);
        low | (high << 32)
    }

    /// random.randrange(n): as many bits as n has, until the number is below n.
    fn randrange(&mut self, n: i64) -> i64 {
        let mut k: i64 = 0;
        while n >> k > 0 {
            k += 1;
        }
        let mut r = self.getrandbits(k);
        while r >= n {
            r = self.getrandbits(k);
        }
        r
    }
}

/// The globals TIMESTAMP and MOVES, which every board shares.
#[derive(Debug, Clone)]
struct Clock {
    timestamp: i64,
    moves: i64,
}

fn to_pos(x: i64, y: i64) -> i64 {
    y * SIZE + x
}

#[derive(Debug, Clone, PartialEq)]
struct Square {
    pos: i64,
    timestamp: i64,
    removestamp: i64,
    zobrist_strings: [i64; 3],
    neighbours: Vec<i64>,
    color: i64,
    reference: i64,
    ledges: i64,
    used: bool,
    temp_ledges: i64,
}

impl Square {
    fn new(pos: i64, random: &mut Random, clock: &Clock) -> Square {
        Square {
            pos,
            timestamp: clock.timestamp,
            removestamp: clock.timestamp,
            zobrist_strings: [
                random.randrange(9223372036854775807),
                random.randrange(9223372036854775807),
                random.randrange(9223372036854775807),
            ],
            neighbours: Vec::new(),
            color: EMPTY,
            reference: 0,
            ledges: 0,
            used: false,
            temp_ledges: 0,
        }
    }

    fn set_neighbours(&mut self) {
        let (x, y) = (self.pos % SIZE, self.pos / SIZE);
        self.neighbours = Vec::new();
        for (dx, dy) in [(-1, 0), (1, 0), (0, -1), (0, 1)] {
            let (newx, newy) = (x + dx, y + dy);
            if 0 <= newx && newx < SIZE && 0 <= newy && newy < SIZE {
                self.neighbours.push(to_pos(newx, newy));
            }
        }
    }
}

#[derive(Debug, Clone)]
struct EmptySet {
    empties: Vec<i64>,
    empty_pos: Vec<i64>,
}

impl EmptySet {
    fn new() -> EmptySet {
        let mut empty_set = EmptySet {
            empties: Vec::new(),
            empty_pos: Vec::new(),
        };
        for pos in 0..SIZE * SIZE {
            empty_set.empties.push(pos);
            empty_set.empty_pos.push(pos);
        }
        empty_set
    }

    fn add(&mut self, pos: i64) {
        *race_std::item_mut(&mut self.empty_pos, pos) = self.empties.len() as i64;
        self.empties.push(pos);
    }

    fn remove(&mut self, pos: i64) {
        self.set(
            *race_std::item(&self.empty_pos, pos),
            *race_std::item(&self.empties, self.empties.len() as i64 - 1),
        );
        self.empties.pop();
    }

    fn set(&mut self, i: i64, pos: i64) {
        *race_std::item_mut(&mut self.empties, i) = pos;
        *race_std::item_mut(&mut self.empty_pos, pos) = i;
    }
}

#[derive(Debug, Clone)]
struct ZobristHash {
    hash_set: HashSet<i64>,
    hash: i64,
}

impl ZobristHash {
    fn new(squares: &[Square]) -> ZobristHash {
        let mut zobrist_hash = ZobristHash {
            hash_set: HashSet::new(),
            hash: 0,
        };
        for square in squares {
            zobrist_hash.hash ^= square.zobrist_strings[EMPTY as usize];
        }
        zobrist_hash.hash_set.insert(zobrist_hash.hash);
        zobrist_hash
    }

    fn update(&mut self, square: &Square, color: i64) {
        self.hash ^= *race_std::item(&square.zobrist_strings, square.color);
        self.hash ^= *race_std::item(&square.zobrist_strings, color);
    }

    fn add(&mut self) {
        self.hash_set.insert(self.hash);
    }

    fn dupe(&self) -> bool {
        self.hash_set.contains(&self.hash)
    }
}

#[derive(Debug, Clone)]
struct Board {
    squares: Vec<Square>,
    emptyset: EmptySet,
    zobrist: ZobristHash,
    color: i64,
    finished: bool,
    lastmove: i64,
    history: Vec<i64>,
    white_dead: i64,
    black_dead: i64,
}

impl Board {
    fn new(random: &mut Random, clock: &Clock) -> Board {
        let mut all_squares: Vec<Square> = Vec::new();
        for pos in 0..SIZE * SIZE {
            all_squares.push(Square::new(pos, random, clock));
        }
        for square in all_squares.iter_mut() {
            square.set_neighbours();
        }
        let mut board = Board {
            squares: all_squares,
            emptyset: EmptySet::new(),
            zobrist: ZobristHash::new(&[]),
            color: BLACK,
            finished: false,
            lastmove: -2,
            history: Vec::new(),
            white_dead: 0,
            black_dead: 0,
        };
        board.reset();
        board
    }

    fn reset(&mut self) {
        for square in self.squares.iter_mut() {
            square.color = EMPTY;
            square.used = false;
        }
        self.emptyset = EmptySet::new();
        self.zobrist = ZobristHash::new(&self.squares);
        self.color = BLACK;
        self.finished = false;
        self.lastmove = -2;
        self.history = Vec::new();
        self.white_dead = 0;
        self.black_dead = 0;
    }

    fn r#move(&mut self, pos: i64, clock: &mut Clock) {
        if pos != PASS {
            self.move_square(pos, self.color, clock);
            self.emptyset.remove(race_std::item(&self.squares, pos).pos);
        } else if self.lastmove == PASS {
            self.finished = true;
        }
        if self.color == BLACK {
            self.color = WHITE;
        } else {
            self.color = BLACK;
        }
        self.lastmove = pos;
        self.history.push(pos);
    }

    fn random_move(&mut self, random: &mut Random, clock: &mut Clock) -> i64 {
        self.random_choice(random, clock)
    }

    fn useful_fast(&self, square: i64) -> bool {
        if !race_std::item(&self.squares, square).used {
            for &neighbour in &race_std::item(&self.squares, square).neighbours {
                if race_std::item(&self.squares, neighbour).color == EMPTY {
                    return true;
                }
            }
        }
        false
    }

    fn useful(&mut self, pos: i64, clock: &mut Clock) -> bool {
        clock.timestamp += 1;
        let square = pos;
        if self.useful_fast(square) {
            return true;
        }
        let old_hash = self.zobrist.hash;
        self.zobrist
            .update(race_std::item(&self.squares, square), self.color);
        let mut empties: i64 = 0;
        let mut opps: i64 = 0;
        let mut weak_opps: i64 = 0;
        let mut neighs: i64 = 0;
        let mut weak_neighs: i64 = 0;
        for i in 0..race_std::item(&self.squares, square).neighbours.len() {
            let neighbour = race_std::item(&self.squares, square).neighbours[i];
            let neighcolor = race_std::item(&self.squares, neighbour).color;
            if neighcolor == EMPTY {
                empties += 1;
                continue;
            }
            let neighbour_ref = self.find(neighbour, false);
            if race_std::item(&self.squares, neighbour_ref).timestamp != clock.timestamp {
                if neighcolor == self.color {
                    neighs += 1;
                } else {
                    opps += 1;
                }
                race_std::item_mut(&mut self.squares, neighbour_ref).timestamp = clock.timestamp;
                race_std::item_mut(&mut self.squares, neighbour_ref).temp_ledges =
                    race_std::item(&self.squares, neighbour_ref).ledges;
            }
            race_std::item_mut(&mut self.squares, neighbour_ref).temp_ledges -= 1;
            if race_std::item(&self.squares, neighbour_ref).temp_ledges == 0 {
                if neighcolor == self.color {
                    weak_neighs += 1;
                } else {
                    weak_opps += 1;
                    self.remove_square(neighbour_ref, neighbour_ref, false, clock);
                }
            }
        }
        let dupe = self.zobrist.dupe();
        self.zobrist.hash = old_hash;
        let strong_neighs = neighs - weak_neighs;
        let strong_opps = opps - weak_opps;
        !dupe
            && (empties != 0
                || weak_opps != 0
                || (strong_neighs != 0 && (strong_opps != 0 || weak_neighs != 0)))
    }

    fn useful_moves(&mut self, clock: &mut Clock) -> Vec<i64> {
        let mut moves: Vec<i64> = Vec::new();
        for i in 0..self.emptyset.empties.len() {
            let pos = self.emptyset.empties[i];
            if self.useful(pos, clock) {
                moves.push(pos);
            }
        }
        moves
    }

    fn replay(&mut self, history: &[i64], clock: &mut Clock) {
        for &pos in history {
            self.r#move(pos, clock);
        }
    }

    fn score(&self, color: i64) -> f64 {
        let mut count = if color == WHITE {
            KOMI + self.black_dead as f64
        } else {
            self.white_dead as f64
        };
        for square in &self.squares {
            let squarecolor = square.color;
            if squarecolor == color {
                count += 1.0;
            } else if squarecolor == EMPTY {
                let mut surround: i64 = 0;
                for &neighbour in &square.neighbours {
                    if race_std::item(&self.squares, neighbour).color == color {
                        surround += 1;
                    }
                }
                if surround == square.neighbours.len() as i64 {
                    count += 1.0;
                }
            }
        }
        count
    }

    /// Square.move
    fn move_square(&mut self, square: i64, color: i64, clock: &mut Clock) {
        clock.timestamp += 1;
        clock.moves += 1;
        self.zobrist
            .update(race_std::item(&self.squares, square), color);
        race_std::item_mut(&mut self.squares, square).color = color;
        race_std::item_mut(&mut self.squares, square).reference = square;
        race_std::item_mut(&mut self.squares, square).ledges = 0;
        race_std::item_mut(&mut self.squares, square).used = true;
        for i in 0..race_std::item(&self.squares, square).neighbours.len() {
            let neighbour = race_std::item(&self.squares, square).neighbours[i];
            let neighcolor = race_std::item(&self.squares, neighbour).color;
            if neighcolor == EMPTY {
                race_std::item_mut(&mut self.squares, square).ledges += 1;
            } else {
                let neighbour_ref = self.find(neighbour, true);
                if neighcolor == color {
                    if race_std::item(&self.squares, neighbour_ref).reference != square {
                        race_std::item_mut(&mut self.squares, square).ledges +=
                            race_std::item(&self.squares, neighbour_ref).ledges;
                        race_std::item_mut(&mut self.squares, neighbour_ref).reference = square;
                    }
                    race_std::item_mut(&mut self.squares, square).ledges -= 1;
                } else {
                    race_std::item_mut(&mut self.squares, neighbour_ref).ledges -= 1;
                    if race_std::item(&self.squares, neighbour_ref).ledges == 0 {
                        self.remove_square(neighbour, neighbour_ref, true, clock);
                    }
                }
            }
        }
        self.zobrist.add();
    }

    /// Square.remove
    fn remove_square(&mut self, square: i64, reference: i64, update: bool, clock: &Clock) {
        self.zobrist
            .update(race_std::item(&self.squares, square), EMPTY);
        race_std::item_mut(&mut self.squares, square).removestamp = clock.timestamp;
        if update {
            race_std::item_mut(&mut self.squares, square).color = EMPTY;
            self.emptyset.add(race_std::item(&self.squares, square).pos);
        }
        for i in 0..race_std::item(&self.squares, square).neighbours.len() {
            let neighbour = race_std::item(&self.squares, square).neighbours[i];
            if race_std::item(&self.squares, neighbour).color != EMPTY
                && race_std::item(&self.squares, neighbour).removestamp != clock.timestamp
            {
                let neighbour_ref = self.find(neighbour, update);
                if neighbour_ref == reference {
                    self.remove_square(neighbour, reference, update, clock);
                } else if update {
                    race_std::item_mut(&mut self.squares, neighbour_ref).ledges += 1;
                }
            }
        }
    }

    /// Square.find
    fn find(&mut self, square: i64, update: bool) -> i64 {
        let mut reference = race_std::item(&self.squares, square).reference;
        if reference != square {
            reference = self.find(reference, update);
            if update {
                race_std::item_mut(&mut self.squares, square).reference = reference;
            }
        }
        reference
    }

    /// EmptySet.random_choice, which asks the board whether a move is useful.
    fn random_choice(&mut self, random: &mut Random, clock: &mut Clock) -> i64 {
        let mut choices = self.emptyset.empties.len() as i64;
        while choices != 0 {
            let i = (random.random() * choices as f64) as i64;
            let pos = *race_std::item(&self.emptyset.empties, i);
            if self.useful(pos, clock) {
                return pos;
            }
            choices -= 1;
            self.emptyset
                .set(i, *race_std::item(&self.emptyset.empties, choices));
            self.emptyset.set(choices, pos);
        }
        PASS
    }
}

#[derive(Debug, Clone, PartialEq)]
struct UCTNode {
    bestchild: Option<i64>,
    pos: i64,
    wins: i64,
    losses: i64,
    pos_child: Vec<i64>,
    parent: Option<i64>,
    unexplored: Vec<i64>,
}

/// The nodes of a search, which the Python links to each other: the first one is the root.
#[derive(Debug, Clone)]
struct Tree {
    nodes: Vec<UCTNode>,
}

impl Tree {
    /// UCTNode.play: uct tree search
    fn play(&mut self, start: i64, board: &mut Board, random: &mut Random, clock: &mut Clock) {
        let color = board.color;
        let mut node = start;
        let mut path = vec![node];
        loop {
            let pos = self.select(node, random);
            if pos == PASS {
                break;
            }
            board.r#move(pos, clock);
            let mut child = *race_std::item(&race_std::item(&self.nodes, node).pos_child, pos);
            if child == NO_NODE {
                self.nodes.push(UCTNode {
                    bestchild: None,
                    pos: -1,
                    wins: 0,
                    losses: 0,
                    pos_child: vec![NO_NODE; (SIZE * SIZE) as usize],
                    parent: None,
                    unexplored: Vec::new(),
                });
                child = self.nodes.len() as i64 - 1;
                *race_std::item_mut(
                    &mut race_std::item_mut(&mut self.nodes, node).pos_child,
                    pos,
                ) = child;
                race_std::item_mut(&mut self.nodes, child).unexplored = board.useful_moves(clock);
                race_std::item_mut(&mut self.nodes, child).pos = pos;
                race_std::item_mut(&mut self.nodes, child).parent = Some(node);
                path.push(child);
                break;
            }
            path.push(child);
            node = child;
        }
        self.random_playout(board, random, clock);
        self.update_path(board, color, &path);
    }

    /// UCTNode.select: unexplored children first, then according to uct value
    fn select(&mut self, node: i64, random: &mut Random) -> i64 {
        if !race_std::item(&self.nodes, node).unexplored.is_empty() {
            let i = random.randrange(race_std::item(&self.nodes, node).unexplored.len() as i64);
            let pos = *race_std::item(&race_std::item(&self.nodes, node).unexplored, i);
            *race_std::item_mut(&mut race_std::item_mut(&mut self.nodes, node).unexplored, i) =
                *race_std::item(
                    &race_std::item(&self.nodes, node).unexplored,
                    race_std::item(&self.nodes, node).unexplored.len() as i64 - 1,
                );
            race_std::item_mut(&mut self.nodes, node).unexplored.pop();
            pos
        } else if let Some(bestchild) = race_std::item(&self.nodes, node).bestchild {
            race_std::item(&self.nodes, bestchild).pos
        } else {
            PASS
        }
    }

    /// UCTNode.random_playout: random play until both players pass
    fn random_playout(&self, board: &mut Board, random: &mut Random, clock: &mut Clock) {
        for _ in 0..MAXMOVES {
            if board.finished {
                break;
            }
            {
                let __arg0: i64 = board.random_move(random, clock);
                board.r#move(__arg0, clock);
            }
        }
    }

    /// UCTNode.update_path: update win/loss count along path
    fn update_path(&mut self, board: &Board, color: i64, path: &[i64]) {
        let wins = board.score(BLACK) >= board.score(WHITE);
        let mut turn = color;
        for &node in path {
            if turn == BLACK {
                turn = WHITE;
            } else {
                turn = BLACK;
            }
            if wins == (turn == BLACK) {
                race_std::item_mut(&mut self.nodes, node).wins += 1;
            } else {
                race_std::item_mut(&mut self.nodes, node).losses += 1;
            }
            if let Some(parent) = race_std::item(&self.nodes, node).parent {
                race_std::item_mut(&mut self.nodes, parent).bestchild = self.best_child(parent);
            }
        }
    }

    /// UCTNode.score
    fn score(&self, node: i64) -> f64 {
        let winrate = race_std::item(&self.nodes, node).wins as f64
            / (race_std::item(&self.nodes, node).wins + race_std::item(&self.nodes, node).losses)
                as f64;
        let parent = race_std::item(&self.nodes, node)
            .parent
            .unwrap_or_else(|| panic!("a scored node has a parent"));
        let parentvisits =
            race_std::item(&self.nodes, parent).wins + race_std::item(&self.nodes, parent).losses;
        if parentvisits == 0 {
            return winrate;
        }
        let nodevisits =
            race_std::item(&self.nodes, node).wins + race_std::item(&self.nodes, node).losses;
        winrate + ((parentvisits as f64).ln() / (5 * nodevisits) as f64).sqrt()
    }

    /// UCTNode.best_child
    fn best_child(&self, node: i64) -> Option<i64> {
        let mut maxscore: f64 = -1.0;
        let mut maxchild: Option<i64> = None;
        for &child in &race_std::item(&self.nodes, node).pos_child {
            if child != NO_NODE && self.score(child) > maxscore {
                maxchild = Some(child);
                maxscore = self.score(child);
            }
        }
        maxchild
    }

    /// UCTNode.best_visited
    fn best_visited(&self, node: i64) -> Option<i64> {
        let mut maxvisits: i64 = -1;
        let mut maxchild: Option<i64> = None;
        for &child in &race_std::item(&self.nodes, node).pos_child {
            if child != NO_NODE
                && (race_std::item(&self.nodes, child).wins
                    + race_std::item(&self.nodes, child).losses)
                    > maxvisits
            {
                (maxvisits, maxchild) = (
                    race_std::item(&self.nodes, child).wins
                        + race_std::item(&self.nodes, child).losses,
                    Some(child),
                );
            }
        }
        maxchild
    }
}

fn computer_move(board: &mut Board, random: &mut Random, clock: &mut Clock) -> i64 {
    let pos = board.random_move(random, clock);
    if pos == PASS {
        return PASS;
    }
    let mut tree = Tree {
        nodes: vec![UCTNode {
            bestchild: None,
            pos: -1,
            wins: 0,
            losses: 0,
            pos_child: vec![NO_NODE; (SIZE * SIZE) as usize],
            parent: None,
            unexplored: Vec::new(),
        }],
    };
    tree.nodes[0].unexplored = board.useful_moves(clock);
    let mut nboard = Board::new(random, clock);
    for _ in 0..GAMES {
        let node: i64 = 0;
        nboard.reset();
        nboard.replay(&board.history, clock);
        tree.play(node, &mut nboard, random, clock);
    }
    let best = tree
        .best_visited(0)
        .unwrap_or_else(|| panic!("the root has children"));
    race_std::item(&tree.nodes, best).pos
}

fn versus_cpu(random: &mut Random, clock: &mut Clock) -> i64 {
    random.seed(1);
    let mut board = Board::new(random, clock);
    computer_move(&mut board, random, clock)
}

fn main() {
    let runs = env::args().skip(1).collect::<Vec<String>>()[0]
        .parse::<i64>()
        .unwrap_or(1);
    let mut random = Random {
        mt: vec![0; N as usize],
        index: N,
    };
    let mut clock = Clock {
        timestamp: 0,
        moves: 0,
    };
    let mut best = PASS;
    for _ in 0..runs {
        let start = Instant::now();
        for _ in 0..CALLS {
            best = versus_cpu(&mut random, &mut clock);
        }
        eprintln!("loop {:?}", start.elapsed().as_secs_f64());
    }
    println!(
        "best move {best}, moves {}, next random {:?}",
        clock.moves,
        random.random()
    );
}
