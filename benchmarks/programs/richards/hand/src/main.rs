//! richards of pyperformance (../pyperformance/bm_richards), the Richards benchmark after the BCPL of Martin Richards
//! (1981) and the Java of Mario Wolczko, as a Rust developer writes it: the scheduler owns its tasks and its packets
//! in vectors, a link is an index, and the record of each kind of task is a variant of an enum. Under the MIT
//! license of ../pyperformance/COPYING, as pyperformance distributes it.

use std::time::Instant;

const I_IDLE: usize = 1;
const I_WORK: usize = 2;
const I_HANDLERA: usize = 3;
const I_HANDLERB: usize = 4;
const I_DEVA: usize = 5;
const I_DEVB: usize = 6;
const K_DEV: u32 = 1000;
const K_WORK: u32 = 1001;
const BUFSIZE: usize = 4;
const TASKTABSIZE: usize = 10;
const ITERATIONS: usize = 20;

/// The flags of a task: packet pending, waiting, holding.
type State = (bool, bool, bool);
const RUNNING: State = (false, false, false);
const WAITING: State = (false, true, false);
const WAITING_WITH_PACKET: State = (true, true, false);

#[derive(Clone, Copy)]
struct Packet {
    link: Option<usize>,
    ident: usize,
    kind: u32,
    datum: usize,
    data: [u8; BUFSIZE],
}

#[derive(Clone, Copy)]
enum Rec {
    Device {
        pending: Option<usize>,
    },
    Handler {
        work_in: Option<usize>,
        device_in: Option<usize>,
    },
    Idle {
        control: u32,
        count: u32,
    },
    Work {
        destination: usize,
        count: u8,
    },
}

struct Task {
    link: Option<usize>,
    ident: usize,
    priority: u32,
    input: Option<usize>,
    packet_pending: bool,
    task_waiting: bool,
    task_holding: bool,
    rec: Rec,
}

#[derive(Default)]
struct Scheduler {
    tasks: Vec<Task>,
    packets: Vec<Packet>,
    task_tab: [Option<usize>; TASKTABSIZE],
    task_list: Option<usize>,
    hold_count: u32,
    qpkt_count: u32,
}

impl Scheduler {
    fn new_packet(&mut self, link: Option<usize>, ident: usize, kind: u32) -> Option<usize> {
        self.packets.push(Packet {
            link,
            ident,
            kind,
            datum: 0,
            data: [0; BUFSIZE],
        });
        Some(self.packets.len() - 1)
    }

    fn add_task(
        &mut self,
        ident: usize,
        priority: u32,
        input: Option<usize>,
        state: State,
        rec: Rec,
    ) {
        let (packet_pending, task_waiting, task_holding) = state;
        self.tasks.push(Task {
            link: self.task_list,
            ident,
            priority,
            input,
            packet_pending,
            task_waiting,
            task_holding,
            rec,
        });
        self.task_list = Some(self.tasks.len() - 1);
        self.task_tab[ident] = self.task_list;
    }

    /// Puts a packet at the end of a queue, and gives the queue.
    fn append_to(&mut self, packet: usize, queue: Option<usize>) -> usize {
        self.packets[packet].link = None;
        let Some(head) = queue else {
            return packet;
        };
        let mut last = head;
        while let Some(next) = self.packets[last].link {
            last = next;
        }
        self.packets[last].link = Some(packet);
        head
    }

    fn find(&self, ident: usize) -> usize {
        self.task_tab[ident].unwrap_or_else(|| panic!("bad task id {ident}"))
    }

    fn wait(&mut self, t: usize) -> Option<usize> {
        self.tasks[t].task_waiting = true;
        Some(t)
    }

    fn hold(&mut self, t: usize) -> Option<usize> {
        self.hold_count += 1;
        self.tasks[t].task_holding = true;
        self.tasks[t].link
    }

    fn release(&mut self, t: usize, ident: usize) -> Option<usize> {
        let other = self.find(ident);
        self.tasks[other].task_holding = false;
        Some(if self.tasks[other].priority > self.tasks[t].priority {
            other
        } else {
            t
        })
    }

    fn queue_packet(&mut self, t: usize, packet: usize) -> Option<usize> {
        let target = self.find(self.packets[packet].ident);
        self.qpkt_count += 1;
        self.packets[packet].link = None;
        self.packets[packet].ident = self.tasks[t].ident;
        if self.tasks[target].input.is_none() {
            self.tasks[target].input = Some(packet);
            self.tasks[target].packet_pending = true;
            if self.tasks[target].priority > self.tasks[t].priority {
                return Some(target);
            }
        } else {
            self.append_to(packet, self.tasks[target].input);
        }
        Some(t)
    }

    fn run_task(&mut self, t: usize) -> Option<usize> {
        let task = &mut self.tasks[t];
        let mut message = None;
        if task.packet_pending && task.task_waiting && !task.task_holding {
            message = task.input;
            task.input = message.and_then(|packet| self.packets[packet].link);
            task.packet_pending = task.input.is_some();
            task.task_waiting = false;
        }
        match task.rec {
            Rec::Device { .. } => self.device(t, message),
            Rec::Handler { .. } => self.handler(t, message),
            Rec::Idle { .. } => self.idle(t),
            Rec::Work { .. } => self.work(t, message),
        }
    }

    fn device(&mut self, t: usize, message: Option<usize>) -> Option<usize> {
        let Rec::Device { pending } = &mut self.tasks[t].rec else {
            unreachable!("a device task has a device record")
        };
        match message {
            None => match pending.take() {
                None => self.wait(t),
                Some(packet) => self.queue_packet(t, packet),
            },
            Some(packet) => {
                *pending = Some(packet);
                self.hold(t)
            }
        }
    }

    fn handler(&mut self, t: usize, message: Option<usize>) -> Option<usize> {
        let Rec::Handler {
            mut work_in,
            mut device_in,
        } = self.tasks[t].rec
        else {
            unreachable!("a handler task has a handler record")
        };
        if let Some(packet) = message {
            if self.packets[packet].kind == K_WORK {
                work_in = Some(self.append_to(packet, work_in));
            } else {
                device_in = Some(self.append_to(packet, device_in));
            }
        }
        let next = match (work_in, device_in) {
            (None, _) => None,
            (Some(work), _) if self.packets[work].datum >= BUFSIZE => {
                work_in = self.packets[work].link;
                Some(work)
            }
            (Some(_), None) => None,
            (Some(work), Some(device)) => {
                device_in = self.packets[device].link;
                let count = self.packets[work].datum;
                self.packets[device].datum = usize::from(self.packets[work].data[count]);
                self.packets[work].datum = count + 1;
                Some(device)
            }
        };
        self.tasks[t].rec = Rec::Handler { work_in, device_in };
        match next {
            Some(packet) => self.queue_packet(t, packet),
            None => self.wait(t),
        }
    }

    fn idle(&mut self, t: usize) -> Option<usize> {
        let Rec::Idle { control, count } = &mut self.tasks[t].rec else {
            unreachable!("the idle task has an idle record")
        };
        *count -= 1;
        if *count == 0 {
            return self.hold(t);
        }
        let device = if *control & 1 == 0 { I_DEVA } else { I_DEVB };
        *control = if device == I_DEVA {
            *control / 2
        } else {
            (*control / 2) ^ 0xD008
        };
        self.release(t, device)
    }

    fn work(&mut self, t: usize, message: Option<usize>) -> Option<usize> {
        let Some(packet) = message else {
            return self.wait(t);
        };
        let Rec::Work { destination, count } = &mut self.tasks[t].rec else {
            unreachable!("the work task has a work record")
        };
        *destination = if *destination == I_HANDLERA {
            I_HANDLERB
        } else {
            I_HANDLERA
        };
        let packet_data = &mut self.packets[packet];
        packet_data.ident = *destination;
        packet_data.datum = 0;
        for byte in &mut packet_data.data {
            *count = if *count == 26 { 1 } else { *count + 1 };
            *byte = b'A' + *count - 1;
        }
        self.queue_packet(t, packet)
    }

    fn schedule(&mut self) {
        let mut next = self.task_list;
        while let Some(t) = next {
            let task = &self.tasks[t];
            next = if task.task_holding || (!task.packet_pending && task.task_waiting) {
                task.link
            } else {
                self.run_task(t)
            };
        }
    }

    fn run(&mut self, iterations: usize) -> bool {
        for _ in 0..iterations {
            self.hold_count = 0;
            self.qpkt_count = 0;
            self.add_task(
                I_IDLE,
                0,
                None,
                RUNNING,
                Rec::Idle {
                    control: 1,
                    count: 10000,
                },
            );

            let queue = self.new_packet(None, 0, K_WORK);
            let queue = self.new_packet(queue, 0, K_WORK);
            let work = Rec::Work {
                destination: I_HANDLERA,
                count: 0,
            };
            self.add_task(I_WORK, 1000, queue, WAITING_WITH_PACKET, work);

            for (ident, priority) in [(I_HANDLERA, 2000), (I_HANDLERB, 3000)] {
                let device = if ident == I_HANDLERA { I_DEVA } else { I_DEVB };
                let mut queue = None;
                for _ in 0..3 {
                    queue = self.new_packet(queue, device, K_DEV);
                }
                let handler = Rec::Handler {
                    work_in: None,
                    device_in: None,
                };
                self.add_task(ident, priority, queue, WAITING_WITH_PACKET, handler);
            }

            self.add_task(I_DEVA, 4000, None, WAITING, Rec::Device { pending: None });
            self.add_task(I_DEVB, 5000, None, WAITING, Rec::Device { pending: None });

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
    let mut scheduler = Scheduler::default();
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
