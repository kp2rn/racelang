//! go of pyperformance (../pyperformance/bm_go), a Go player that searches with UCT and random playouts, as a Rust
//! developer writes it: squares and search nodes in vectors, indexes for the links, a set of positions that hashes its
//! random Zobrist keys as they are, and the Mersenne Twister of CPython's module random, so that the choices are those
//! of the Python. Under the MIT license of ../pyperformance/COPYING, as pyperformance distributes it.

use std::collections::HashSet;
use std::hash::{BuildHasherDefault, Hasher};
use std::time::Instant;

/// Hashes a Zobrist key as it is: the key is already random, so SipHash would only cost time.
#[derive(Default)]
struct ZobristHasher(u64);

impl Hasher for ZobristHasher {
    fn finish(&self) -> u64 {
        self.0
    }

    fn write(&mut self, _: &[u8]) {
        unreachable!("the set holds u64 keys only")
    }

    fn write_u64(&mut self, key: u64) {
        self.0 = key;
    }
}

const SIZE: usize = 9;
const AREA: usize = SIZE * SIZE;
const GAMES: usize = 200;
const KOMI: f64 = 7.5;
const MAXMOVES: usize = AREA * 3;
const CALLS: usize = 4;

#[derive(Clone, Copy, PartialEq, Eq)]
enum Color {
    Empty,
    White,
    Black,
}

impl Color {
    fn opponent(self) -> Color {
        if self == Color::Black {
            Color::White
        } else {
            Color::Black
        }
    }
}

/// The generator of CPython's module random: MT19937, seeded as `random.seed(n)` seeds it.
struct Random {
    mt: [u32; 624],
    index: usize,
}

impl Random {
    fn new() -> Random {
        Random {
            mt: [0; 624],
            index: 624,
        }
    }

    fn seed(&mut self, seed: u32) {
        let mt = &mut self.mt;
        mt[0] = 19_650_218;
        for i in 1..624 {
            mt[i] = 1_812_433_253u32
                .wrapping_mul(mt[i - 1] ^ (mt[i - 1] >> 30))
                .wrapping_add(i as u32);
        }
        let mut i = 1;
        for _ in 0..624 {
            mt[i] = (mt[i] ^ (mt[i - 1] ^ (mt[i - 1] >> 30)).wrapping_mul(1_664_525))
                .wrapping_add(seed);
            i += 1;
            if i >= 624 {
                mt[0] = mt[623];
                i = 1;
            }
        }
        for _ in 0..623 {
            mt[i] = (mt[i] ^ (mt[i - 1] ^ (mt[i - 1] >> 30)).wrapping_mul(1_566_083_941))
                .wrapping_sub(i as u32);
            i += 1;
            if i >= 624 {
                mt[0] = mt[623];
                i = 1;
            }
        }
        mt[0] = 0x8000_0000;
        self.index = 624;
    }

    fn next_u32(&mut self) -> u32 {
        if self.index >= 624 {
            for k in 0..624 {
                let y = (self.mt[k] & 0x8000_0000) | (self.mt[(k + 1) % 624] & 0x7fff_ffff);
                let magic = if y & 1 == 1 { 0x9908_b0df } else { 0 };
                self.mt[k] = self.mt[(k + 397) % 624] ^ (y >> 1) ^ magic;
            }
            self.index = 0;
        }
        let mut y = self.mt[self.index];
        self.index += 1;
        y ^= y >> 11;
        y ^= (y << 7) & 0x9d2c_5680;
        y ^= (y << 15) & 0xefc6_0000;
        y ^ (y >> 18)
    }

    /// `random.random()`
    fn random(&mut self) -> f64 {
        let a = self.next_u32() >> 5;
        let b = self.next_u32() >> 6;
        (f64::from(a) * 67_108_864.0 + f64::from(b)) * (1.0 / 9_007_199_254_740_992.0)
    }

    /// `random.getrandbits(bits)`, for at most 64 bits.
    fn bits(&mut self, bits: u32) -> u64 {
        if bits <= 32 {
            return u64::from(self.next_u32() >> (32 - bits));
        }
        let low = u64::from(self.next_u32());
        low | (u64::from(self.next_u32() >> (64 - bits)) << 32)
    }

    /// `random.randrange(n)`
    fn below(&mut self, n: u64) -> u64 {
        let bits = u64::BITS - n.leading_zeros();
        loop {
            let r = self.bits(bits);
            if r < n {
                return r;
            }
        }
    }
}

/// What the Python keeps in globals: its generator, TIMESTAMP and MOVES.
struct Game {
    random: Random,
    timestamp: u64,
    moves: u64,
}

struct Square {
    timestamp: u64,
    removestamp: u64,
    zobrist: [u64; 3],
    neighbours: Vec<usize>,
    color: Color,
    reference: usize,
    ledges: i32,
    used: bool,
    temp_ledges: i32,
}

struct Board {
    squares: Vec<Square>,
    empties: Vec<usize>,
    empty_pos: Vec<usize>,
    hash: u64,
    hash_set: HashSet<u64, BuildHasherDefault<ZobristHasher>>,
    color: Color,
    finished: bool,
    last_was_pass: bool,
    history: Vec<Option<usize>>,
}

impl Board {
    fn new(game: &mut Game) -> Board {
        let squares = (0..AREA)
            .map(|pos| {
                let zobrist = [(); 3].map(|()| game.random.below(i64::MAX as u64));
                let (x, y) = (pos % SIZE, pos / SIZE);
                let mut neighbours = Vec::with_capacity(4);
                for (dx, dy) in [(-1, 0), (1, 0), (0, -1), (0, 1)] {
                    if let (Some(nx), Some(ny)) =
                        (x.checked_add_signed(dx), y.checked_add_signed(dy))
                        && nx < SIZE
                        && ny < SIZE
                    {
                        neighbours.push(ny * SIZE + nx);
                    }
                }
                Square {
                    timestamp: game.timestamp,
                    removestamp: game.timestamp,
                    zobrist,
                    neighbours,
                    color: Color::Empty,
                    reference: pos,
                    ledges: 0,
                    used: false,
                    temp_ledges: 0,
                }
            })
            .collect();
        let mut board = Board {
            squares,
            empties: Vec::new(),
            empty_pos: Vec::new(),
            hash: 0,
            hash_set: HashSet::default(),
            color: Color::Black,
            finished: false,
            last_was_pass: false,
            history: Vec::new(),
        };
        board.reset();
        board
    }

    fn reset(&mut self) {
        for square in &mut self.squares {
            square.color = Color::Empty;
            square.used = false;
        }
        self.empties = (0..AREA).collect();
        self.empty_pos = (0..AREA).collect();
        self.hash = self.squares.iter().fold(0, |hash, square| {
            hash ^ square.zobrist[Color::Empty as usize]
        });
        self.hash_set.clear();
        self.hash_set.insert(self.hash);
        self.color = Color::Black;
        self.finished = false;
        self.last_was_pass = false;
        self.history.clear();
    }

    fn update_hash(&mut self, pos: usize, color: Color) {
        let square = &self.squares[pos];
        self.hash ^= square.zobrist[square.color as usize] ^ square.zobrist[color as usize];
    }

    fn set_empty(&mut self, i: usize, pos: usize) {
        self.empties[i] = pos;
        self.empty_pos[pos] = i;
    }

    fn play(&mut self, mv: Option<usize>, game: &mut Game) {
        match mv {
            Some(pos) => {
                self.move_square(pos, game);
                let last = *self.empties.last().expect("the square was empty");
                self.set_empty(self.empty_pos[pos], last);
                self.empties.pop();
            }
            None if self.last_was_pass => self.finished = true,
            None => {}
        }
        self.color = self.color.opponent();
        self.last_was_pass = mv.is_none();
        self.history.push(mv);
    }

    fn move_square(&mut self, pos: usize, game: &mut Game) {
        game.timestamp += 1;
        game.moves += 1;
        let color = self.color;
        self.update_hash(pos, color);
        let square = &mut self.squares[pos];
        square.color = color;
        square.reference = pos;
        square.ledges = 0;
        square.used = true;
        for i in 0..self.squares[pos].neighbours.len() {
            let neighbour = self.squares[pos].neighbours[i];
            let neighcolor = self.squares[neighbour].color;
            if neighcolor == Color::Empty {
                self.squares[pos].ledges += 1;
                continue;
            }
            let reference = self.find(neighbour, true);
            if neighcolor == color {
                if self.squares[reference].reference != pos {
                    self.squares[pos].ledges += self.squares[reference].ledges;
                    self.squares[reference].reference = pos;
                }
                self.squares[pos].ledges -= 1;
            } else {
                self.squares[reference].ledges -= 1;
                if self.squares[reference].ledges == 0 {
                    self.remove(neighbour, reference, true, game);
                }
            }
        }
        self.hash_set.insert(self.hash);
    }

    fn remove(&mut self, pos: usize, reference: usize, update: bool, game: &Game) {
        self.update_hash(pos, Color::Empty);
        self.squares[pos].removestamp = game.timestamp;
        if update {
            self.squares[pos].color = Color::Empty;
            self.empty_pos[pos] = self.empties.len();
            self.empties.push(pos);
        }
        for i in 0..self.squares[pos].neighbours.len() {
            let neighbour = self.squares[pos].neighbours[i];
            let square = &self.squares[neighbour];
            if square.color != Color::Empty && square.removestamp != game.timestamp {
                let neighbour_ref = self.find(neighbour, update);
                if neighbour_ref == reference {
                    self.remove(neighbour, reference, update, game);
                } else if update {
                    self.squares[neighbour_ref].ledges += 1;
                }
            }
        }
    }

    fn find(&mut self, pos: usize, update: bool) -> usize {
        let mut reference = self.squares[pos].reference;
        if reference != pos {
            reference = self.find(reference, update);
            if update {
                self.squares[pos].reference = reference;
            }
        }
        reference
    }

    fn useful_fast(&self, pos: usize) -> bool {
        let square = &self.squares[pos];
        !square.used
            && square
                .neighbours
                .iter()
                .any(|&n| self.squares[n].color == Color::Empty)
    }

    fn useful(&mut self, pos: usize, game: &mut Game) -> bool {
        game.timestamp += 1;
        if self.useful_fast(pos) {
            return true;
        }
        let old_hash = self.hash;
        self.update_hash(pos, self.color);
        let (mut empties, mut opps, mut weak_opps, mut neighs, mut weak_neighs) = (0, 0, 0, 0, 0);
        for i in 0..self.squares[pos].neighbours.len() {
            let neighbour = self.squares[pos].neighbours[i];
            let neighcolor = self.squares[neighbour].color;
            if neighcolor == Color::Empty {
                empties += 1;
                continue;
            }
            let reference = self.find(neighbour, false);
            let square = &mut self.squares[reference];
            if square.timestamp != game.timestamp {
                if neighcolor == self.color {
                    neighs += 1;
                } else {
                    opps += 1;
                }
                square.timestamp = game.timestamp;
                square.temp_ledges = square.ledges;
            }
            square.temp_ledges -= 1;
            if square.temp_ledges == 0 {
                if neighcolor == self.color {
                    weak_neighs += 1;
                } else {
                    weak_opps += 1;
                    self.remove(reference, reference, false, game);
                }
            }
        }
        let dupe = self.hash_set.contains(&self.hash);
        self.hash = old_hash;
        let strong_neighs = neighs - weak_neighs;
        let strong_opps = opps - weak_opps;
        !dupe
            && (empties != 0
                || weak_opps != 0
                || (strong_neighs != 0 && (strong_opps != 0 || weak_neighs != 0)))
    }

    fn useful_moves(&mut self, game: &mut Game) -> Vec<usize> {
        let mut moves = Vec::new();
        for i in 0..self.empties.len() {
            let pos = self.empties[i];
            if self.useful(pos, game) {
                moves.push(pos);
            }
        }
        moves
    }

    fn random_move(&mut self, game: &mut Game) -> Option<usize> {
        let mut choices = self.empties.len();
        while choices > 0 {
            let i = (game.random.random() * choices as f64) as usize;
            let pos = self.empties[i];
            if self.useful(pos, game) {
                return Some(pos);
            }
            choices -= 1;
            self.set_empty(i, self.empties[choices]);
            self.set_empty(choices, pos);
        }
        None
    }

    fn score(&self, color: Color) -> f64 {
        let mut count = if color == Color::White { KOMI } else { 0.0 };
        for square in &self.squares {
            let surrounded = || {
                square
                    .neighbours
                    .iter()
                    .all(|&n| self.squares[n].color == color)
            };
            if square.color == color || (square.color == Color::Empty && surrounded()) {
                count += 1.0;
            }
        }
        count
    }
}

struct Node {
    best_child: Option<usize>,
    pos: usize,
    wins: u32,
    losses: u32,
    children: [Option<usize>; AREA],
    parent: Option<usize>,
    unexplored: Vec<usize>,
}

impl Node {
    fn new(pos: usize, parent: Option<usize>, unexplored: Vec<usize>) -> Node {
        Node {
            best_child: None,
            pos,
            wins: 0,
            losses: 0,
            children: [None; AREA],
            parent,
            unexplored,
        }
    }

    fn visits(&self) -> u32 {
        self.wins + self.losses
    }
}

struct Tree {
    nodes: Vec<Node>,
}

impl Tree {
    fn play(&mut self, board: &mut Board, game: &mut Game) {
        let color = board.color;
        let mut node = 0;
        let mut path = vec![node];
        while let Some(pos) = self.select(node, game) {
            board.play(Some(pos), game);
            if let Some(child) = self.nodes[node].children[pos] {
                path.push(child);
                node = child;
            } else {
                let unexplored = board.useful_moves(game);
                self.nodes.push(Node::new(pos, Some(node), unexplored));
                let child = self.nodes.len() - 1;
                self.nodes[node].children[pos] = Some(child);
                path.push(child);
                break;
            }
        }
        for _ in 0..MAXMOVES {
            if board.finished {
                break;
            }
            let mv = board.random_move(game);
            board.play(mv, game);
        }
        self.update_path(board, color, &path);
    }

    fn select(&mut self, node: usize, game: &mut Game) -> Option<usize> {
        let unexplored = &mut self.nodes[node].unexplored;
        if !unexplored.is_empty() {
            let i = game.random.below(unexplored.len() as u64) as usize;
            return Some(unexplored.swap_remove(i));
        }
        self.nodes[node]
            .best_child
            .map(|child| self.nodes[child].pos)
    }

    fn update_path(&mut self, board: &Board, mut color: Color, path: &[usize]) {
        let wins = board.score(Color::Black) >= board.score(Color::White);
        for &node in path {
            color = color.opponent();
            if wins == (color == Color::Black) {
                self.nodes[node].wins += 1;
            } else {
                self.nodes[node].losses += 1;
            }
            if let Some(parent) = self.nodes[node].parent {
                self.nodes[parent].best_child = self.best_child(parent);
            }
        }
    }

    fn score(&self, node: usize) -> f64 {
        let node = &self.nodes[node];
        let winrate = f64::from(node.wins) / f64::from(node.visits());
        let parent_visits = self.nodes[node.parent.expect("a scored node has a parent")].visits();
        if parent_visits == 0 {
            return winrate;
        }
        winrate + (f64::from(parent_visits).ln() / f64::from(5 * node.visits())).sqrt()
    }

    fn best_child(&self, node: usize) -> Option<usize> {
        let mut best = None;
        let mut best_score = -1.0;
        for child in self.nodes[node].children.iter().flatten() {
            let score = self.score(*child);
            if score > best_score {
                best = Some(*child);
                best_score = score;
            }
        }
        best
    }

    fn best_visited(&self, node: usize) -> Option<usize> {
        let mut best = None;
        let mut most = -1;
        for &child in self.nodes[node].children.iter().flatten() {
            let visits = i64::from(self.nodes[child].visits());
            if visits > most {
                best = Some(child);
                most = visits;
            }
        }
        best
    }
}

fn computer_move(board: &mut Board, game: &mut Game) -> Option<usize> {
    board.random_move(game)?;
    let unexplored = board.useful_moves(game);
    let mut tree = Tree {
        nodes: vec![Node::new(0, None, unexplored)],
    };
    let mut nboard = Board::new(game);
    for _ in 0..GAMES {
        nboard.reset();
        for &mv in &board.history {
            nboard.play(mv, game);
        }
        tree.play(&mut nboard, game);
    }
    tree.best_visited(0).map(|child| tree.nodes[child].pos)
}

fn versus_cpu(game: &mut Game) -> Option<usize> {
    game.random.seed(1);
    let mut board = Board::new(game);
    computer_move(&mut board, game)
}

fn main() {
    let runs: usize = std::env::args()
        .nth(1)
        .and_then(|arg| arg.parse().ok())
        .unwrap_or(1);
    let mut game = Game {
        random: Random::new(),
        timestamp: 0,
        moves: 0,
    };
    let mut best = None;
    for _ in 0..runs {
        let start = Instant::now();
        for _ in 0..CALLS {
            best = versus_cpu(&mut game);
        }
        eprintln!("loop {:?}", start.elapsed().as_secs_f64());
    }
    let best = best.map_or(-1, |pos| pos as i64);
    println!(
        "best move {best}, moves {}, next random {:?}",
        game.moves,
        game.random.random()
    );
}
