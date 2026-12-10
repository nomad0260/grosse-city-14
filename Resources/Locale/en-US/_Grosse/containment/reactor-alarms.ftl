# RTM reactor: warnings and alarm announcements.
# Sources: DarkCoreAlarmSystem.GetMessage, ContainmentConsoleWindow.BuildWarning /
# BuildContainmentWarning / BuildProjectorBreakdown / footer, CoolingBlockCoolantSystem.OnExamined,
# ContainmentStabilizerSystem popups.
# Numbers are passed already formatted (no NUMBER() in this fork).
# Percent values arrive as whole numbers 0-100; the "%" sign is written here, in the text.

## Chat alarm announcements (DarkCoreAlarmSystem), sender is reactor-sender.

reactor-sender = RTM
reactor-assembly-report = RTM assembly: { $summary }

reactor-alarm-overload = RTM. Grid overload. Output { $output } kW, load { $load } kW. Reduce the load or raise core output.
reactor-alarm-unstable = RTM. Stability { $stability }/100, containment { $integrity }/100. Active emitters { $active } of { $total }. Check cartridges, beams and cooling.
reactor-alarm-expanding = RTM. Core expansion { $expansion }/200, stability { $stability }/100. Facility decay in { $seconds } s. Raise stabilization.
reactor-alarm-compressing = RTM. Compression { $compression }, density { $density }/200. Collapse in { $seconds } s. Lower compression or emitter intensity.
reactor-alarm-expanding-stopped = RTM. Core expansion { $expansion }/200, stability { $stability }/100. Facility decay in { $seconds } s. Rods are dropped, but the core has not cooled: cool the loop.
reactor-alarm-containment-failure-stopped = RTM. Containment lost. Containment { $integrity }/100. Meltdown in { $seconds } s. Rods are dropped, but containment did not recover. All personnel leave the compartment.
reactor-alarm-start-aborted = RTM. Startup aborted: start conditions failed. Reactor stopped, rods dropped.
reactor-alarm-emergency-stop = RTM. Emergency shutdown. Reactor stopped, power to the grid is cut.
reactor-alarm-clear = RTM. Emergency cleared. Reactor is nominal, the facility is not threatened.
reactor-alarm-temperature-critical = RTM. Critical temperature { $temperature } K. Equipment is failing and containment is collapsing on its own. Shut the reactor down immediately.
reactor-alarm-temperature-high = RTM. Temperature { $temperature } K is above 700 K. Emitters and support systems are taking damage. Add cooling or lower the intensity.
reactor-alarm-containment-failure = RTM. Containment lost. Containment { $integrity }/100. Meltdown in { $seconds } s. All personnel leave the compartment.
reactor-alarm-generic = RTM. Reactor parameters out of tolerance.

## Console warning banner (BuildWarning).

reactor-warning-no-core = No link to the core. Check terminal power and distance to the core.
reactor-warning-temperature-critical = CRITICAL TEMPERATURE: equipment is failing. Shut the reactor down immediately.
reactor-warning-temperature-damage = Temperature above 700 K: emitters and support systems are taking damage.
reactor-warning-temperature-emitters = Temperature above 500 K: emitter efficiency is reduced.
reactor-warning-temperature-check = Temperature above 300 K: check the cooling.
reactor-warning-compression-critical = Critical compression. Collapse in { $seconds } s. Immediately reduce emitter intensity or field power.
reactor-warning-compression-high = Compression above normal: { $compression } / { $threshold }. Lower the emitters or swap the Digamma — collapse is not imminent.
reactor-warning-expanding = The core is expanding. Check cartridges and raise emitter stabilization.
reactor-warning-expanding-hot = The core has not cooled and is still expanding. Cool the loop, or it will decay.
reactor-warning-stopped = Reactor stopped.
reactor-warning-destroyed = Catastrophe. The facility is destroyed.
reactor-warning-nominal = All systems nominal.
reactor-warning-containment-lost = Containment lost. The reactor is about to melt down.
reactor-warning-overload = Output is below grid load. Reduce the load or raise core output.
reactor-warning-unstable = Stability below normal. Check cartridges, emitter power and integrity.
reactor-warning-initialization = Core stabilization in progress.

## Containment panel (BuildContainmentWarning).

reactor-containment-stopped = Reactor stopped. Containment is not required.
reactor-containment-critical = Critical compression. Lower the emitters or swap the Digamma.
reactor-containment-high = Compression above normal. Lower the emitters or swap the Digamma.
reactor-containment-low = Containment below normal. Check the field and cooling.
reactor-containment-nominal = Containment nominal.

## Cooling hints.

reactor-cooling-stopped = Reactor stopped. Cooling is not required.
reactor-cooling-nominal = Cooling keeps up with the current heat load.
reactor-cooling-insufficient = Cooling cannot remove the heat fast enough. Reduce emitter intensity.

## Cooling block examination (CoolingBlockCoolantSystem.OnExamined).

reactor-cooling-block-empty = Tank empty: fill it with coolant from a canister.
reactor-cooling-block-mixture = Mixed coolants in the tank: heat removal is reduced.
reactor-cooling-block-sump-full = Sump full: drain the waste, the block is not cooling.
reactor-cooling-block-no-transfer = The block is not removing heat: check the coolant, tank temperature and contamination.
reactor-cooling-block-pair = One block serves one emitter — keep it close to its emitter.

## Emitter and cartridge warnings (ContainmentStabilizerSystem).

reactor-emitter-cartridge-spent = Cartridge spent. Emitter stopped; a radioactive cartridge was left inside.
reactor-emitter-cartridge-present = A cartridge is already installed. Remove it first.
reactor-emitter-cartridge-depleted = A spent cartridge emits no beam. Recycle it.
reactor-emitter-cartridge-installed = { $cartridge }-cartridge installed.
reactor-emitter-cartridge-removed = Cartridge removed, emitter stopped.
reactor-emitter-repaired = Emitter repaired: { $integrity }% integrity.

## Emitter — cooler pair line on the console dashboard.

reactor-console-emitters-missing = Emitters not found.
reactor-console-no-pairs = No emitter–cooler pairs.
reactor-console-pairs = Pairs: { $pairs }
reactor-console-beams-ok = all beams firing
reactor-console-beams-partial = not all beams firing

## Console footer status lamps.

reactor-footer-core-none = Core: No link
reactor-footer-core-active = Core: Active
reactor-footer-core-off = Core: Stopped
reactor-footer-emitters-none = Emitters: No link
reactor-footer-emitters-nominal = Emitters: Nominal
reactor-footer-emitters-check = Emitters: Check
reactor-footer-cooling-none = Cooling: No link
reactor-footer-cooling-nominal = Cooling: Nominal
reactor-footer-cooling-attention = Cooling: Attention

## Cartridges.

reactor-cartridge-alpha = Alpha
reactor-cartridge-beta = Beta
reactor-cartridge-gamma = Gamma
reactor-cartridge-digamma = Digamma
reactor-cartridge-none = none
reactor-cartridge-empty = no cartridge

## Assembly summary.

reactor-assembly-offline = { $index }: { $name } — not running
reactor-assembly-no-cooler = { $index }: { $name } — no cooler (needs { $heat })
reactor-assembly-no-liquid = no coolant
reactor-assembly-ok = ok
reactor-assembly-short = NOT ENOUGH
reactor-assembly-pair = { $index }: { $name } + { $coolant } { $capacity }/{ $heat } — { $verdict }
reactor-assembly-none = emitters not found

## Core, support and emitter examination.

reactor-core-task = [color=lightblue]Task:[/color] keep the reaction nominal.
reactor-core-console = Start and stop from the central RTM console.
reactor-support-task-loop = hold chamber integrity
reactor-support-task-screen = cut radiation from the core
reactor-support-task-cooling = pull heat off the reactor
reactor-support-task-generic = service the reactor
reactor-support-task = [color=lightblue]Task:[/color] { $task }.
reactor-support-integrity = Integrity: [color={$color}]{ $integrity }%[/color]. Repair with a welder.
reactor-support-cooling = Cooling power: { $power } heat/s. Serves the nearest emitter.
reactor-support-clamps = Bonus: +{ $stability } stabilization, +{ $containment } containment. Clamps must sit on the core.
reactor-distributor-task = [color=lightblue]Task:[/color] send reactor output into the grid.
reactor-distributor-status = Load: { $load } kW. Integrity: [color={$color}]{ $integrity }%[/color]. Repair with a welder.
reactor-support-repaired = System integrity: { $integrity }%
reactor-distributor-repaired = Distributor integrity: { $integrity }%

reactor-start-running = The reactor is already running.
reactor-start-hot = Core has not cooled: { $temperature } K. Start is possible below { $limit } K.
reactor-start-lockout = Rods are returning: { $seconds } s left.
reactor-start-emitter-off = Emitter { $index } is off.
reactor-start-no-cartridge = Emitter { $index } has no working cartridge.
reactor-start-broken = Emitter { $index } is broken.
reactor-start-overdrive = Emitter { $index } is in overdrive: { $intensity }% (start allows at most { $limit }%).
reactor-start-no-cooling = Emitter { $index } has no working cooling.
reactor-start-no-emitters = The reactor has no emitters.

reactor-emitter-status = Emitter: intensity { $intensity }%, integrity { $integrity }%
reactor-emitter-no-cartridge = [color=red]No cartridge installed.[/color]
reactor-emitter-cartridge-status = Cartridge: [color=lightblue]{ $name }[/color], resource { $resource }/{ $max }
reactor-emitter-no-core = [color=red]Core link: none[/color] (no core in link range)
reactor-emitter-beam-off = [color=orange]Beam off[/color]
reactor-emitter-beam-on = [color=cyan]Beam active[/color]

## Cooler lines that were not in the banners above.

reactor-cooling-block-contents = Coolant: { $name }, { $amount } units, contamination { $contamination }%.
reactor-cooling-block-rate = Heat removal: { $power } heat/s.
reactor-cooling-block-drain-verb = Drain coolant into a container
reactor-cooling-block-drained = Drained { $amount } units of coolant.

## Console window.

reactor-ui-title = RTM · Central reactor
reactor-ui-brand = Universal
reactor-ui-brand-sub = Union
reactor-ui-nav-reactor = ◈   Reactor
reactor-ui-nav-systems = ▤   Systems
reactor-ui-nav-settings = ⚙   Settings
reactor-ui-circuit = RTM-01 · CONTROL LOOP
reactor-ui-stability = ◈  Stability
reactor-ui-stability-hint = nominal
reactor-ui-temperature = ◉  Temperature
reactor-ui-temperature-hint = core
reactor-ui-output = ϟ  Power output
reactor-ui-output-hint = grid
reactor-ui-containment = ⬡  Containment
reactor-ui-containment-hint = field
reactor-ui-start = ▶  Start core
reactor-ui-scram = ■  Emergency stop
reactor-ui-scram-confirm = ⚠  Confirm shutdown
reactor-ui-telemetry = ⌁  Telemetry
reactor-ui-diagnostics-tab = ⚒  Diagnostics
reactor-ui-range-1m = 1m
reactor-ui-range-5m = 5m
reactor-ui-range-15m = 15m
reactor-ui-range-1h = 1h
reactor-ui-legend-stability = Stability
reactor-ui-legend-temperature = Temperature
reactor-ui-legend-output = Output
reactor-ui-diagnostics = Core and loop diagnostics.
reactor-ui-diagnostics-hint = The summary updates with telemetry.
reactor-ui-systems = REACTOR SYSTEMS
reactor-ui-systems-hint = Emitter integrity, cartridges and containment-field parameters.
reactor-ui-projectors = STABILIZATION EMITTERS
reactor-ui-projectors-hint = Intensity sets beam load and cartridge use.
reactor-ui-header-health = INTEGRITY · COOLANT · CARTRIDGE
reactor-ui-header-cartridge = CARTRIDGE / COOLANT
reactor-ui-header-toggle = ON
reactor-ui-header-intensity = INTENSITY
reactor-ui-on = ON
reactor-ui-off = OFF
reactor-ui-field = CONTAINMENT FIELD
reactor-ui-field-compression = Field compression
reactor-ui-cooling = COOLING
reactor-ui-settings = REACTOR SETTINGS
reactor-ui-settings-hint = Core output, grid balance and the radiation loop.
reactor-ui-power = CORE OUTPUT
reactor-ui-power-caption = Core output
reactor-ui-load = GRID BALANCE
reactor-ui-radiation = RADIATION

reactor-ui-mode-reactor = Reactor
reactor-ui-mode-reactor-sub = Station central reactor
reactor-ui-mode-emitters = Emitters
reactor-ui-mode-emitters-sub = Core stabilization loop
reactor-ui-mode-field = Field
reactor-ui-mode-field-sub = Containment chamber
reactor-ui-mode-power = Power
reactor-ui-mode-power-sub = Energy and load
reactor-ui-mode-log = Log
reactor-ui-mode-log-sub = Reactor diagnostics
reactor-ui-mode-terminal = RTM
reactor-ui-mode-terminal-sub = Control terminal

reactor-ui-status-none = No link
reactor-ui-status-stopped = System stopped
reactor-ui-status-nominal = System nominal
reactor-ui-status-unstable = System unstable
reactor-ui-signal-lost = SIGNAL LOST
reactor-ui-glitch-warning = No link to the core. The channel is damaged.
reactor-ui-no-core-short = No link to the core.
reactor-ui-dashboard = Core [color={$stabilityColor}]{ $stability }/100[/color] · field [color={$fieldColor}]{ $field }/100[/color] · radiation { $radiation } rad/s · emitters { $active }/{ $total }
reactor-ui-projectors-missing = not found
reactor-ui-projectors-count = active [color={$color}]{ $active }[/color] of { $total }
reactor-ui-projectors-offline = no link
reactor-ui-density = density [color={$color}]{ $density }[/color]/200
reactor-ui-compression = compression [color={$color}]{ $compression }/{ $threshold }[/color]
reactor-ui-field-stats = stability [color={$stabilityColor}]{ $stability }[/color] · containment [color={$fieldColor}]{ $field }[/color] · expansion { $expansion }/200
reactor-ui-cooling-status = efficiency [color={$color}]{ $efficiency }[/color] · { $heat }/{ $capacity } units
reactor-ui-power-value = core [color={$color}]{ $scale }%[/color] · output { $output } kW
reactor-ui-power-stopped = Reactor stopped. Start it to feed the grid.
reactor-ui-power-overdrive = Overdrive: more energy, but emitters heat and wear faster, background rises, stability falls and containment sags.
reactor-ui-power-ok = Output covers the grid load.
reactor-ui-power-short = Output is below the load — the grid is drawing from reserves.
reactor-ui-load-line = output [color={$color}]{ $output }[/color] MW · load { $load } MW
reactor-ui-radiation-line = [color={$color}]{ $radiation }[/color] rad/s
reactor-ui-start-none = No link to the core
reactor-ui-start-running = Core is already running
reactor-ui-start-ready = Ready to start
reactor-ui-scram-unavailable = Unavailable
reactor-ui-scram-confirm-hint = Press again within 3 seconds
reactor-ui-scram-irreversible = Irreversible shutdown
