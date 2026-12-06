// Written by hand: the Rust that Cartable must emit for main.race.

//! richards of pyperformance (../pyperformance/bm_richards), ported line by line: the Richards
//! benchmark, after the BCPL of Martin Richards (1981) and the Java of Mario Wolczko. Race keeps an
//! object in one place, where the Python shares tasks and packets between lists: the work area
//! owns them in two lists, and a link, a queue or a task is a position in them. The methods of the
//! tasks are methods of the work area, the four kinds of tasks are a `kind`, the records of their
//! state one struct, and the code that tracing runs, never, is left out. The original names "Java
//! version: Copyright (C) 1995 Sun Microsystems, Inc."; pyperformance distributes it under the MIT
//! license of ../pyperformance/COPYING.

use std::env;
use std::time::Instant;

const I_IDLE: i64 = 1;
const I_WORK: i64 = 2;
const I_HANDLERA: i64 = 3;
const I_HANDLERB: i64 = 4;
const I_DEVA: i64 = 5;
const I_DEVB: i64 = 6;
const K_DEV: i64 = 1000;
const K_WORK: i64 = 1001;
const BUFSIZE: i64 = 4;
const TASKTABSIZE: i64 = 10;
const NO_TASK: i64 = -1;
const A: i64 = 'A' as i64;
const ITERATIONS: i64 = 20;

#[derive(Debug, Clone, Copy, PartialEq)]
struct Packet {
    link: Option<i64>,
    ident: i64,
    kind: i64,
    datum: i64,
    data: [i64; BUFSIZE as usize],
}

/// The records of the four kinds of tasks, in one struct: each kind uses its own fields.
#[derive(Debug, Clone, Copy, PartialEq)]
struct TaskRec {
    pending: Option<i64>,
    control: i64,
    count: i64,
    work_in: Option<i64>,
    device_in: Option<i64>,
    destination: i64,
}

#[derive(Debug, Clone, Copy, PartialEq)]
struct TaskState {
    packet_pending: bool,
    task_waiting: bool,
    task_holding: bool,
}

impl TaskState {
    fn set_packet_pending(&mut self) -> TaskState {
        self.packet_pending = true;
        self.task_waiting = false;
        self.task_holding = false;
        *self
    }

    fn set_waiting(&mut self) -> TaskState {
        self.packet_pending = false;
        self.task_waiting = true;
        self.task_holding = false;
        *self
    }

    fn set_running(&mut self) -> TaskState {
        self.packet_pending = false;
        self.task_waiting = false;
        self.task_holding = false;
        *self
    }

    fn set_waiting_with_packet(&mut self) -> TaskState {
        self.packet_pending = true;
        self.task_waiting = true;
        self.task_holding = false;
        *self
    }

    fn is_task_holding_or_waiting(self) -> bool {
        self.task_holding || (!self.packet_pending && self.task_waiting)
    }

    fn is_waiting_with_packet(self) -> bool {
        self.packet_pending && self.task_waiting && !self.task_holding
    }
}

#[derive(Debug, Clone, Copy, PartialEq)]
enum TaskKind {
    Device,
    Handler,
    Idle,
    Work,
}

#[derive(Debug, Clone, Copy, PartialEq)]
struct Task {
    link: Option<i64>,
    ident: i64,
    priority: i64,
    input: Option<i64>,
    state: TaskState,
    handle: TaskRec,
    kind: TaskKind,
}

#[derive(Debug, Clone)]
struct TaskWorkArea {
    task_tab: Vec<i64>,
    task_list: Option<i64>,
    hold_count: i64,
    qpkt_count: i64,
    tasks: Vec<Task>,
    packets: Vec<Packet>,
}

impl TaskWorkArea {
    /// Packet(l, i, k): a new packet, given as its position.
    fn new_packet(&mut self, l: Option<i64>, i: i64, k: i64) -> i64 {
        self.packets.push(Packet {
            link: l,
            ident: i,
            kind: k,
            datum: 0,
            data: [0; BUFSIZE as usize],
        });
        self.packets.len() as i64 - 1
    }

    /// Packet.append_to: puts a packet at the end of a queue, and gives the queue.
    fn append_to(&mut self, packet: i64, lst: Option<i64>) -> i64 {
        race_std::item_mut(&mut self.packets, packet).link = None;
        match lst {
            None => packet,
            Some(head) => {
                let mut p = head;
                let mut next = race_std::item(&self.packets, p).link;
                while let Some(n) = next {
                    p = n;
                    next = race_std::item(&self.packets, p).link;
                }
                race_std::item_mut(&mut self.packets, p).link = Some(packet);
                head
            }
        }
    }

    /// Task(i, p, w, initialState, r), which a task of each kind calls.
    fn add_task(
        &mut self,
        i: i64,
        p: i64,
        w: Option<i64>,
        initial_state: TaskState,
        r: TaskRec,
        kind: TaskKind,
    ) {
        self.tasks.push(Task {
            link: self.task_list,
            ident: i,
            priority: p,
            input: w,
            state: initial_state,
            handle: r,
            kind,
        });
        self.task_list = Some(self.tasks.len() as i64 - 1);
        *race_std::item_mut(&mut self.task_tab, i) = self.tasks.len() as i64 - 1;
    }

    fn add_packet(&mut self, task: i64, p: i64, old: i64) -> i64 {
        if race_std::item(&self.tasks, task).input.is_none() {
            race_std::item_mut(&mut self.tasks, task).input = Some(p);
            race_std::item_mut(&mut self.tasks, task)
                .state
                .packet_pending = true;
            if race_std::item(&self.tasks, task).priority
                > race_std::item(&self.tasks, old).priority
            {
                return task;
            }
        } else {
            self.append_to(p, race_std::item(&self.tasks, task).input);
        }
        old
    }

    fn run_task(&mut self, task: i64) -> Option<i64> {
        let mut msg: Option<i64> = None;
        if race_std::item(&self.tasks, task)
            .state
            .is_waiting_with_packet()
            && let Some(input) = race_std::item(&self.tasks, task).input
        {
            msg = Some(input);
            race_std::item_mut(&mut self.tasks, task).input =
                race_std::item(&self.packets, input).link;
            if race_std::item(&self.tasks, task).input.is_none() {
                race_std::item_mut(&mut self.tasks, task)
                    .state
                    .set_running();
            } else {
                race_std::item_mut(&mut self.tasks, task)
                    .state
                    .set_packet_pending();
            }
        }
        match race_std::item(&self.tasks, task).kind {
            TaskKind::Device => self.device_fn(task, msg),
            TaskKind::Handler => self.handler_fn(task, msg),
            TaskKind::Idle => self.idle_fn(task),
            TaskKind::Work => self.work_fn(task, msg),
        }
    }

    fn wait_task(&mut self, task: i64) -> Option<i64> {
        race_std::item_mut(&mut self.tasks, task).state.task_waiting = true;
        Some(task)
    }

    fn hold(&mut self, task: i64) -> Option<i64> {
        self.hold_count += 1;
        race_std::item_mut(&mut self.tasks, task).state.task_holding = true;
        race_std::item(&self.tasks, task).link
    }

    fn release(&mut self, task: i64, i: i64) -> Option<i64> {
        let t = self.findtcb(i);
        race_std::item_mut(&mut self.tasks, t).state.task_holding = false;
        if race_std::item(&self.tasks, t).priority > race_std::item(&self.tasks, task).priority {
            return Some(t);
        }
        Some(task)
    }

    fn qpkt(&mut self, task: i64, pkt: i64) -> Option<i64> {
        let t = self.findtcb(race_std::item(&self.packets, pkt).ident);
        self.qpkt_count += 1;
        race_std::item_mut(&mut self.packets, pkt).link = None;
        race_std::item_mut(&mut self.packets, pkt).ident = race_std::item(&self.tasks, task).ident;
        Some(self.add_packet(t, pkt, task))
    }

    fn findtcb(&self, id: i64) -> i64 {
        let t = *race_std::item(&self.task_tab, id);
        if t == NO_TASK {
            panic!("Bad task id {id}");
        }
        t
    }

    /// DeviceTask.fn
    fn device_fn(&mut self, task: i64, pkt: Option<i64>) -> Option<i64> {
        match pkt {
            None => match race_std::item(&self.tasks, task).handle.pending {
                None => self.wait_task(task),
                Some(pending) => {
                    race_std::item_mut(&mut self.tasks, task).handle.pending = None;
                    self.qpkt(task, pending)
                }
            },
            Some(packet) => {
                race_std::item_mut(&mut self.tasks, task).handle.pending = Some(packet);
                self.hold(task)
            }
        }
    }

    /// HandlerTask.fn
    fn handler_fn(&mut self, task: i64, pkt: Option<i64>) -> Option<i64> {
        if let Some(packet) = pkt {
            if race_std::item(&self.packets, packet).kind == K_WORK {
                race_std::item_mut(&mut self.tasks, task).handle.work_in =
                    Some(self.append_to(packet, race_std::item(&self.tasks, task).handle.work_in));
            } else {
                race_std::item_mut(&mut self.tasks, task).handle.device_in = Some(
                    self.append_to(packet, race_std::item(&self.tasks, task).handle.device_in),
                );
            }
        }
        let Some(work) = race_std::item(&self.tasks, task).handle.work_in else {
            return self.wait_task(task);
        };
        let count = race_std::item(&self.packets, work).datum;
        if count >= BUFSIZE {
            race_std::item_mut(&mut self.tasks, task).handle.work_in =
                race_std::item(&self.packets, work).link;
            return self.qpkt(task, work);
        }

        let Some(dev) = race_std::item(&self.tasks, task).handle.device_in else {
            return self.wait_task(task);
        };

        race_std::item_mut(&mut self.tasks, task).handle.device_in =
            race_std::item(&self.packets, dev).link;
        race_std::item_mut(&mut self.packets, dev).datum =
            *race_std::item(&race_std::item(&self.packets, work).data, count);
        race_std::item_mut(&mut self.packets, work).datum = count + 1;
        self.qpkt(task, dev)
    }

    /// IdleTask.fn
    fn idle_fn(&mut self, task: i64) -> Option<i64> {
        race_std::item_mut(&mut self.tasks, task).handle.count -= 1;
        if race_std::item(&self.tasks, task).handle.count == 0 {
            self.hold(task)
        } else if race_std::item(&self.tasks, task).handle.control & 1 == 0 {
            race_std::item_mut(&mut self.tasks, task).handle.control /= 2;
            self.release(task, I_DEVA)
        } else {
            race_std::item_mut(&mut self.tasks, task).handle.control =
                race_std::item(&self.tasks, task).handle.control / 2 ^ 0xD008;
            self.release(task, I_DEVB)
        }
    }

    /// WorkTask.fn
    fn work_fn(&mut self, task: i64, pkt: Option<i64>) -> Option<i64> {
        let Some(packet) = pkt else {
            return self.wait_task(task);
        };

        let dest = if race_std::item(&self.tasks, task).handle.destination == I_HANDLERA {
            I_HANDLERB
        } else {
            I_HANDLERA
        };

        race_std::item_mut(&mut self.tasks, task).handle.destination = dest;
        race_std::item_mut(&mut self.packets, packet).ident = dest;
        race_std::item_mut(&mut self.packets, packet).datum = 0;

        for i in 0..BUFSIZE {
            race_std::item_mut(&mut self.tasks, task).handle.count += 1;
            if race_std::item(&self.tasks, task).handle.count > 26 {
                race_std::item_mut(&mut self.tasks, task).handle.count = 1;
            }
            race_std::item_mut(&mut self.packets, packet).data[i as usize] =
                A + race_std::item(&self.tasks, task).handle.count - 1;
        }

        self.qpkt(task, packet)
    }

    fn schedule(&mut self) {
        let mut t = self.task_list;
        while let Some(task) = t {
            if race_std::item(&self.tasks, task)
                .state
                .is_task_holding_or_waiting()
            {
                t = race_std::item(&self.tasks, task).link;
            } else {
                t = self.run_task(task);
            }
        }
    }
}

/// Richards.run
fn run(area: &mut TaskWorkArea, iterations: i64) -> bool {
    for _ in 0..iterations {
        area.hold_count = 0;
        area.qpkt_count = 0;

        area.add_task(
            I_IDLE,
            0,
            None,
            TaskState {
                packet_pending: true,
                task_waiting: false,
                task_holding: false,
            }
            .set_running(),
            TaskRec {
                pending: None,
                control: 1,
                count: 10000,
                work_in: None,
                device_in: None,
                destination: I_HANDLERA,
            },
            TaskKind::Idle,
        );

        let mut wkq: Option<i64> = Some(area.new_packet(None, 0, K_WORK));
        wkq = Some(area.new_packet(wkq, 0, K_WORK));
        area.add_task(
            I_WORK,
            1000,
            wkq,
            TaskState {
                packet_pending: true,
                task_waiting: false,
                task_holding: false,
            }
            .set_waiting_with_packet(),
            TaskRec {
                pending: None,
                control: 1,
                count: 0,
                work_in: None,
                device_in: None,
                destination: I_HANDLERA,
            },
            TaskKind::Work,
        );

        wkq = Some(area.new_packet(None, I_DEVA, K_DEV));
        wkq = Some(area.new_packet(wkq, I_DEVA, K_DEV));
        wkq = Some(area.new_packet(wkq, I_DEVA, K_DEV));
        area.add_task(
            I_HANDLERA,
            2000,
            wkq,
            TaskState {
                packet_pending: true,
                task_waiting: false,
                task_holding: false,
            }
            .set_waiting_with_packet(),
            TaskRec {
                pending: None,
                control: 1,
                count: 0,
                work_in: None,
                device_in: None,
                destination: I_HANDLERA,
            },
            TaskKind::Handler,
        );

        wkq = Some(area.new_packet(None, I_DEVB, K_DEV));
        wkq = Some(area.new_packet(wkq, I_DEVB, K_DEV));
        wkq = Some(area.new_packet(wkq, I_DEVB, K_DEV));
        area.add_task(
            I_HANDLERB,
            3000,
            wkq,
            TaskState {
                packet_pending: true,
                task_waiting: false,
                task_holding: false,
            }
            .set_waiting_with_packet(),
            TaskRec {
                pending: None,
                control: 1,
                count: 0,
                work_in: None,
                device_in: None,
                destination: I_HANDLERA,
            },
            TaskKind::Handler,
        );

        wkq = None;
        area.add_task(
            I_DEVA,
            4000,
            wkq,
            TaskState {
                packet_pending: true,
                task_waiting: false,
                task_holding: false,
            }
            .set_waiting(),
            TaskRec {
                pending: None,
                control: 1,
                count: 0,
                work_in: None,
                device_in: None,
                destination: I_HANDLERA,
            },
            TaskKind::Device,
        );
        area.add_task(
            I_DEVB,
            5000,
            wkq,
            TaskState {
                packet_pending: true,
                task_waiting: false,
                task_holding: false,
            }
            .set_waiting(),
            TaskRec {
                pending: None,
                control: 1,
                count: 0,
                work_in: None,
                device_in: None,
                destination: I_HANDLERA,
            },
            TaskKind::Device,
        );

        area.schedule();

        if area.hold_count != 9297 || area.qpkt_count != 23246 {
            return false;
        }
    }

    true
}

fn main() {
    let runs = env::args().skip(1).collect::<Vec<String>>()[0]
        .parse::<i64>()
        .unwrap_or(1);
    let mut area = TaskWorkArea {
        task_tab: vec![NO_TASK; TASKTABSIZE as usize],
        task_list: None,
        hold_count: 0,
        qpkt_count: 0,
        tasks: Vec::new(),
        packets: Vec::new(),
    };
    let mut ok = true;
    for _ in 0..runs {
        let start = Instant::now();
        ok = run(&mut area, ITERATIONS);
        eprintln!("loop {:?}", start.elapsed().as_secs_f64());
    }
    let status = if ok { "ok" } else { "failed" };
    println!(
        "{status}, holds {}, packets queued {}, tasks {}",
        area.hold_count,
        area.qpkt_count,
        area.tasks.len()
    );
}
