//! richards of pyperformance (../pyperformance/bm_richards), the Richards benchmark after the BCPL of Martin Richards
//! (1981) and the Java of Mario Wolczko, as a Rust developer writes it for speed: the scheduler owns its tasks and its
//! packets in vectors, a link is a `u32` position with `NONE` for none, a task is one struct whose kind is matched
//! once, and each update is made in place. The original names "Java version: Copyright (C) 1995 Sun Microsystems,
//! Inc."; pyperformance distributes it under the MIT license of ../pyperformance/COPYING.

use std::time::Instant;

const I_IDLE: u32 = 1;
const I_WORK: u32 = 2;
const I_HANDLERA: u32 = 3;
const I_HANDLERB: u32 = 4;
const I_DEVA: u32 = 5;
const I_DEVB: u32 = 6;
const K_DEV: u32 = 1000;
const K_WORK: u32 = 1001;
const BUFSIZE: usize = 4;
const TASKTABSIZE: usize = 10;
const ITERATIONS: usize = 20;
/// The link of a packet or a task that links to nothing.
const NONE: u32 = u32::MAX;

#[derive(Clone, Copy)]
struct Packet {
    link: u32,
    ident: u32,
    kind: u32,
    datum: u32,
    data: [u8; BUFSIZE],
}

#[derive(Clone, Copy, PartialEq)]
enum Kind {
    Device,
    Handler,
    Idle,
    Work,
}

/// A task and its record: each kind uses its own fields of the record.
struct Task {
    link: u32,
    ident: u32,
    priority: u32,
    input: u32,
    packet_pending: bool,
    task_waiting: bool,
    task_holding: bool,
    kind: Kind,
    pending: u32,
    work_in: u32,
    device_in: u32,
    control: u32,
    count: u32,
    destination: u32,
}

struct Scheduler {
    tasks: Vec<Task>,
    packets: Vec<Packet>,
    task_tab: [u32; TASKTABSIZE],
    task_list: u32,
    hold_count: u32,
    qpkt_count: u32,
}

/// Puts a packet at the end of a queue, and gives the queue.
fn append_to(packets: &mut [Packet], packet: u32, queue: u32) -> u32 {
    packets[packet as usize].link = NONE;
    if queue == NONE {
        return packet;
    }
    let mut last = queue;
    while packets[last as usize].link != NONE {
        last = packets[last as usize].link;
    }
    packets[last as usize].link = packet;
    queue
}

impl Scheduler {
    fn new() -> Self {
        Scheduler {
            tasks: Vec::new(),
            packets: Vec::new(),
            task_tab: [NONE; TASKTABSIZE],
            task_list: NONE,
            hold_count: 0,
            qpkt_count: 0,
        }
    }

    fn new_packet(&mut self, link: u32, ident: u32, kind: u32) -> u32 {
        self.packets.push(Packet {
            link,
            ident,
            kind,
            datum: 0,
            data: [0; BUFSIZE],
        });
        (self.packets.len() - 1) as u32
    }

    /// Adds a task with its flags: packet pending, waiting.
    fn add_task(&mut self, ident: u32, priority: u32, input: u32, flags: (bool, bool), kind: Kind) {
        let (packet_pending, task_waiting) = flags;
        self.tasks.push(Task {
            link: self.task_list,
            ident,
            priority,
            input,
            packet_pending,
            task_waiting,
            task_holding: false,
            kind,
            pending: NONE,
            work_in: NONE,
            device_in: NONE,
            control: 1,
            count: if kind == Kind::Idle { 10000 } else { 0 },
            destination: I_HANDLERA,
        });
        self.task_list = (self.tasks.len() - 1) as u32;
        self.task_tab[ident as usize] = self.task_list;
    }

    fn find(&self, ident: u32) -> u32 {
        let t = self.task_tab[ident as usize];
        assert!(t != NONE, "bad task id {ident}");
        t
    }

    fn wait(&mut self, t: u32) -> u32 {
        self.tasks[t as usize].task_waiting = true;
        t
    }

    fn hold(&mut self, t: u32) -> u32 {
        self.hold_count += 1;
        let task = &mut self.tasks[t as usize];
        task.task_holding = true;
        task.link
    }

    fn release(&mut self, t: u32, ident: u32) -> u32 {
        let other = self.find(ident);
        self.tasks[other as usize].task_holding = false;
        if self.tasks[other as usize].priority > self.tasks[t as usize].priority {
            other
        } else {
            t
        }
    }

    fn queue_packet(&mut self, t: u32, packet: u32) -> u32 {
        let target = self.find(self.packets[packet as usize].ident);
        self.qpkt_count += 1;
        let ident = self.tasks[t as usize].ident;
        let sent = &mut self.packets[packet as usize];
        sent.link = NONE;
        sent.ident = ident;
        let input = self.tasks[target as usize].input;
        if input == NONE {
            let priority = self.tasks[t as usize].priority;
            let receiver = &mut self.tasks[target as usize];
            receiver.input = packet;
            receiver.packet_pending = true;
            if receiver.priority > priority {
                return target;
            }
        } else {
            append_to(&mut self.packets, packet, input);
        }
        t
    }

    fn run_task(&mut self, t: u32) -> u32 {
        let task = &mut self.tasks[t as usize];
        let packets = &mut self.packets;
        let mut message = NONE;
        if task.packet_pending && task.task_waiting && !task.task_holding {
            message = task.input;
            task.input = packets[message as usize].link;
            task.packet_pending = task.input != NONE;
            task.task_waiting = false;
        }
        match task.kind {
            Kind::Device => {
                if message == NONE {
                    let pending = task.pending;
                    if pending == NONE {
                        return self.wait(t);
                    }
                    task.pending = NONE;
                    self.queue_packet(t, pending)
                } else {
                    task.pending = message;
                    self.hold(t)
                }
            }
            Kind::Handler => {
                if message != NONE {
                    if packets[message as usize].kind == K_WORK {
                        task.work_in = append_to(packets, message, task.work_in);
                    } else {
                        task.device_in = append_to(packets, message, task.device_in);
                    }
                }
                let work = task.work_in;
                if work == NONE {
                    return self.wait(t);
                }
                let count = packets[work as usize].datum as usize;
                if count >= BUFSIZE {
                    task.work_in = packets[work as usize].link;
                    return self.queue_packet(t, work);
                }
                let device = task.device_in;
                if device == NONE {
                    return self.wait(t);
                }
                task.device_in = packets[device as usize].link;
                packets[device as usize].datum = u32::from(packets[work as usize].data[count]);
                packets[work as usize].datum = count as u32 + 1;
                self.queue_packet(t, device)
            }
            Kind::Idle => {
                task.count -= 1;
                if task.count == 0 {
                    return self.hold(t);
                }
                if task.control & 1 == 0 {
                    task.control /= 2;
                    self.release(t, I_DEVA)
                } else {
                    task.control = (task.control / 2) ^ 0xD008;
                    self.release(t, I_DEVB)
                }
            }
            Kind::Work => {
                if message == NONE {
                    return self.wait(t);
                }
                task.destination = if task.destination == I_HANDLERA {
                    I_HANDLERB
                } else {
                    I_HANDLERA
                };
                let mut count = task.count;
                let packet = &mut packets[message as usize];
                packet.ident = task.destination;
                packet.datum = 0;
                for byte in &mut packet.data {
                    count = if count == 26 { 1 } else { count + 1 };
                    *byte = b'A' + count as u8 - 1;
                }
                task.count = count;
                self.queue_packet(t, message)
            }
        }
    }

    fn schedule(&mut self) {
        let mut t = self.task_list;
        while t != NONE {
            let task = &self.tasks[t as usize];
            t = if task.task_holding || (!task.packet_pending && task.task_waiting) {
                task.link
            } else {
                self.run_task(t)
            };
        }
    }

    fn run(&mut self, iterations: usize) -> bool {
        const RUNNING: (bool, bool) = (false, false);
        const WAITING: (bool, bool) = (false, true);
        const WAITING_WITH_PACKET: (bool, bool) = (true, true);
        for _ in 0..iterations {
            self.hold_count = 0;
            self.qpkt_count = 0;
            self.add_task(I_IDLE, 0, NONE, RUNNING, Kind::Idle);

            let queue = self.new_packet(NONE, 0, K_WORK);
            let queue = self.new_packet(queue, 0, K_WORK);
            self.add_task(I_WORK, 1000, queue, WAITING_WITH_PACKET, Kind::Work);

            for (ident, priority, device) in
                [(I_HANDLERA, 2000, I_DEVA), (I_HANDLERB, 3000, I_DEVB)]
            {
                let mut queue = NONE;
                for _ in 0..3 {
                    queue = self.new_packet(queue, device, K_DEV);
                }
                self.add_task(ident, priority, queue, WAITING_WITH_PACKET, Kind::Handler);
            }

            self.add_task(I_DEVA, 4000, NONE, WAITING, Kind::Device);
            self.add_task(I_DEVB, 5000, NONE, WAITING, Kind::Device);

            self.schedule();
            if self.hold_count != 9297 || self.qpkt_count != 23246 {
                return false;
            }
        }
        true
    }
}

fn main() {
    let runs: usize = std::env::args()
        .nth(1)
        .and_then(|arg| arg.parse().ok())
        .unwrap_or(1);
    let mut scheduler = Scheduler::new();
    let mut ok = true;
    for _ in 0..runs {
        let start = Instant::now();
        ok = scheduler.run(ITERATIONS);
        eprintln!("loop {:?}", start.elapsed().as_secs_f64());
    }
    let status = if ok { "ok" } else { "failed" };
    println!(
        "{status}, holds {}, packets queued {}, tasks {}",
        scheduler.hold_count,
        scheduler.qpkt_count,
        scheduler.tasks.len()
    );
}
