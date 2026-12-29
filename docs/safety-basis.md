# Safety basis

!!! warning "Training aid only"
    This page sets out where the game's distances, PPE and procedures come from. It is **not** a
    substitute for site rules, the current standards, the operator's instructions or a qualified (electrically
    skilled) person. Values are simplified for a game. Several standards are paywalled. Where we could not read
    the primary text, the confidence column says so.

**Scope.** Germany/EU first (EN/IEC, DIN VDE, DGUV). US rules (NFPA 70E, OSHA) appear only as a comparison.
Voltage levels in the game: **24 kV** (nominal 20 kV system, Um = 24 kV), **460 V** and **240 V** (both low
voltage, at most 1 kV AC).

**Confidence:** *High* means checked in the primary text or an official extract. *Medium* means a consistent
secondary source or a preview of the standard, with the table itself not seen. *Low* means from memory or
practice only.

## 1. Approach zones (EN 50110-1, DIN VDE 0105-100, DGUV Vorschrift 3)

EN 50110-1:2023 defines the *live working zone* (outer limit DL) and the *vicinity zone* (outer limit DV)
(3.3.2, 3.3.3, 3.7.1). For HV, entering the zone inside DL already counts as live working, even without
contact (3.4.4, Note 1). The 2023 edition moved the old informative Table A.1 into the normative 4.11.2 as
**Table 1 "Estimated values for distances DL and DV"** (seen in the foreword and table of contents of the
preview; the table body was not visible).

| Quantity | 20 kV (Um 24 kV) | LV (≤ 1 kV: 460 V, 240 V) | Source / confidence |
|---|---|---|---|
| DL (live working zone) | 0.22 m (125 kV LIWL) | no contact | DGUV V3 DA § 7 Table 2 (DIN VDE 0105-100). **High** |
| DV (vicinity zone), EN 50110-1 | 1.22 m | 0.3 m | EN 50110-1 Table 1 (ex A.1), values from memory/secondary. **Medium** |
| Protective distance, certain electrical work | 1.5 m (>1 to 30 kV) | 0.5 m | DGUV V3 DA § 7 Table 3. **High** |
| Protective distance, non-electrical work / ordinary persons | 3.0 m (>1 to 110 kV) | 1.0 m | DIN VDE 0105-100 Table 103; DGUV V3 DA § 7 Table 4. **High** |

- DGUV V3 Table 2 also lists DL for 10 kV (0.12 m indoor / 0.15 m outdoor) and 30 kV (0.32 m). Bayernwerk
  recommends 5 m as a general protective distance for third parties.
- The Austrian ESV 2012 (Annex 2) gives 1.5 m (>1 to 30 kV) and 0.5 m (≤ 1 kV) as the outer limit of the
  *Annäherungszone*. This matches DGUV V3 Table 3.
- **Recommendation (more conservative):** the game warns at **1.5 m** (24 kV) and **0.5 m** (LV), and fails
  at DL. Visitors or ordinary persons keep 3.0 m / 1.0 m.

## 2. Installation clearances (EN 61936-1 / IEC 61936-1)

| Quantity | Value for Um 24 kV | Source | Confidence |
|---|---|---|---|
| Minimum clearance N (phase-earth) | 160 mm (LIWL 95 kV), 220 mm (LIWL 125 kV), 270 mm (145 kV) | IEC 61936-1 Table 1 (5.4) | **Medium** (paywalled; consistent with DL 220 mm) |
| Height H of unprotected live parts above accessible surface | H = N + 2 250 mm, min 2 500 mm, so **≈ 2.47–2.5 m** | EN 61936-1:2010 7.2.4 (2021: 7.2.x) | **Medium** |
| Bottom of insulator (lowest part at earth potential) above access level | ≥ 2 250 mm | IEC 61936-1 7.2.x | **Medium** |
| External fence height | ≥ 1 800 mm | IEC 61936-1 7.2.6 (2010) | **Medium** |

- National deviations in EN 61936-1:2010 (seen in the preview) are stricter for outdoor H. Sweden:
  N + 2 500 mm, min 3 000 mm. Finland: N + 2 600 mm, min 2 800 mm, and 5 500 mm above surfaces open to the
  public for Um ≤ 24 kV. These deviations confirm the clause structure (7.2.4 = minimum height over access
  area).
- Barrier and obstacle distances (from memory, **Low**): solid barrier B1 ≥ N, wire mesh B2 ≥ N + 100 mm,
  obstacles (rails, chains) O ≥ N + 300 mm (min 600 mm). Use them only for visual design, not for scoring.
- **Game:** a 5 m tower with live parts at ≥ 3.0 m, insulator bases at ≥ 2.25 m, a fence of 2.0 m around the
  yard; these meet the requirements above. The exception is the unfenced central transformer: its bushing
  terminals at 2.3 m are below H (about 2.5 m), a deliberate hazard (see the game choice under *Values used in the game*).

## 3. PPE and tools

| Item | LV panels (240 V / 460 V) | 24 kV switching / near HV | Standard / confidence |
|---|---|---|---|
| Arc-rated clothing | APC 1 (box test 4 kA, 0.5 s) minimum; APC 2 (7 kA) where the risk assessment needs it | APC 2 for operations on open or older switchgear; closed IAC-tested switchgear lowers the risk | IEC 61482-2, IEC 61482-1-2; DGUV-I 203-077 (2020). **Medium** (kA values secondary) |
| Face protection | Arc face shield (GS-ET-29) | Arc face shield | DGUV GS-ET-29. **Medium** |
| Insulating gloves | **Class 0** (1 000 V AC). Class 00 (500 V) would cover 460 V, but Class 0 gives margin | No glove allows contact at 24 kV in the game. Class 3 (26.5 kV) would be needed for Um 24 kV; Class 2 (17 kV) is not enough. Switch using insulating sticks or operating handles | IEC 60903:2014 classes 00/0/1/2/3/4 = 0.5/1/7.5/17/26.5/36 kV AC. **High** |
| Helmet | Electrically insulating helmet EN 50365 (≤ 1 000 V AC) with chin strap | EN 397 + EN 50365 helmet with face shield (EN 50365 does not rate HV) | **High** |
| Footwear | Safety footwear EN ISO 20345; electrically insulating EN 50321-1 (Class 0) for live LV work | Safety footwear EN ISO 20345 | **Medium** |
| Hand tools | Insulated tools IEC 60900 (1 000 V AC, double-triangle symbol) | Not for HV contact; use insulating sticks (IEC 60832) | **High** |
| Voltage detector | Two-pole LV detector IEC 61243-3 | HV capacitive detector IEC 61243-1, or the panel's voltage detecting system (IEC 61243-5) | **High** |

US comparison: NFPA 70E uses incident-energy analysis or PPE categories 1–4 (cal/cm²) and ASTM D120 gloves
(same class voltages).

## 4. The five safety rules (EN 50110-1:2023, 6.2)

Order and headings, as in the EN 50110-1:2023 table of contents (6.2.2–6.2.6), **High**:

1. Disconnect completely (DE: *Freischalten*).
2. Secure against re-connection (*Gegen Wiedereinschalten sichern*).
3. Verify absence of operating voltage (*Spannungsfreiheit feststellen*).
4. Earthing and short-circuiting (*Erden und Kurzschließen*).
5. Protection against adjacent live parts (*Benachbarte, unter Spannung stehende Teile abdecken oder
   abschranken*).

Then: permission to start work (6.2.7). Re-energising after work (6.2.8) reverses the steps once everyone is
clear. EN 50110-1 allows earthing and short-circuiting to be omitted for LV in some cases. The game always
requires step 4 at 24 kV.

## 5. Thermographic inspection of energised panels

- Prefer **IR windows / viewing ports**, so doors and covers stay closed. A closed, arc-tested enclosure gives
  protection. Opening it removes that protection (dropped tools, loose parts, dirt and animals can start an
  arc) (DGUV FB ETEM FAQ on arc protection). **Medium**
- If covers must be opened: an electrically skilled person does it, under a risk assessment per DGUV-I 203-077,
  wearing arc PPE (APC class, face shield). Stay outside the vicinity zone (DV) with the camera and do not
  reach in. **Medium**
- NFPA 70E (2021, table row in 130.7(C)(15)(A)(a), 2024: 130.5(C)) treats "infrared thermography and other
  noncontact inspections outside the restricted approach boundary", *not including opening doors or covers*,
  as needing no arc-flash PPE. Opening covers is a separate task that does need PPE. NFPA 70B (2023) requires
  periodic IR thermography. **Medium** (secondary reproduction)
- Game, enclosed panels (C06): the camera works only through an IR window, or with arc PPE worn when the door
  is opened. Outdoor equipment with no cover to open (C12) is scanned without contact from outside the zone;
  see the next subsection.

### Thermography of a loose bolted joint (C12)

Basis for case C12: a switch hums or buzzes louder than usual, the player scans it with the thermographic camera
(live heat-map viewfinder), reads the hot joint against the other phases and picks the follow-up.

**Which equipment.** Use the **24 kV outdoor disconnector** (station `disconnector`). C06 already covers an LV
panel through an IR window. Hot contact jaws and bolted terminal pads on disconnectors are a classic
thermography finding: "localized heating in the jaw or latch end typically damages the metal" (Fluke,
substation inspections). The parts sit at ≥ 3.0 m, so the player scans **from the ground outside the 1.5 m
zone** without opening anything. It also tests a common wrong answer: opening the disconnector to stop the
heating, which it cannot do under load (see *Switching*). An LV busbar joint is the alternative. The buzz is
more believable there, but the case would repeat C06 and need an IR window, or arc PPE with the covers
open (section 5). **Medium** (judgement)

**Severity criteria (ΔT).** Compare the same point on the three phases under the same load first. Compare
with ambient second.

| ΔT vs similar component, similar load | ΔT vs ambient air | Classification / action | Source | Confidence |
|---|---|---|---|---|
| 1–3 K | 1–10 K | Possible deficiency; warrants investigation | ANSI/NETA MTS Table 100.18 "Thermographic survey suggested actions based on temperature rise" (MTS-2007, reproduced by Fluke; same table in ATS) | **Medium** (paywalled; NETA-licensed reproduction read) |
| 4–15 K | 11–20 K | Probable deficiency; repair as time permits | same | **Medium** |
| (no entry) | 21–40 K | Monitor until corrective measures can be accomplished | same | **Medium** |
| **> 15 K** | **> 40 K** | **Major discrepancy; repair immediately** | same | **Medium** |

- Other published scales are looser. FLIR (manual, 17.3.5) uses three categories at 100 % of maximum load:
  < 5 K, monitor; 5–30 K, repair as soon as possible; > 30 K, repair immediately. NASA KSC Technique AT-9
  uses rise above reference: 0–10 K nominal, defer; 10–35 K intermediate, 2–4 weeks; 35–65 K serious,
  within the week. TÜV SÜD (US) uses 1–10 / 10–35 / 35–75 / ≥ 75 °C. An older German scheme (Hohenheim
  agricultural study) has groups I–IV at ≤ 10 / 10–35 / 35–70 / > 70 K. NETA is the strictest, so the game
  uses it. Reports must name the criteria set, because the same ΔT is "priority 1" in one scheme and
  "priority 4" in another (Infraspection Institute standard, via a study guide). **Medium** (FLIR, NASA
  read; TÜV and Hohenheim via search extracts)
- **VdS 2858 (2017-11)** governs electro-thermography for German insurers (annual interval, damage report
  sheet with IR and visual image; camera requirements in VdS 2859; method in DIN 54191). We could not read
  its classification thresholds: paywalled, no reliable extract. Do not quote VdS numbers. **Low** for
  content, **High** that it exists
- **IEC TS 62446-3** covers thermography of PV modules and plants only (classes of abnormality). It is not
  a source for bolted joints in switchgear. **Medium**
- **Absolute limits (design).** For a bolted bare-copper connection in air the switchgear temperature-rise
  table allows **50 K rise / 90 °C max**. Silver- or nickel-plated: 75 K / 115 °C (IEC 60694 Table 3, now
  IEC 62271-1 Table 14; 2017 renamed the air/SF6 groups OG/NOG). Spring-loaded contacts start to
  **anneal from about 93 °C** and lose contact force, so a hot joint gets worse (Fluke). **Medium** (older
  table and Schneider guide; 2017 table not read)

**Typical loose-joint readings.** NASA AT-9: a corroded, loose breaker terminal at **63 °C (145 °F)** against
neighbours at **35 °C (95 °F)**, normal again after cleaning and tightening. Most panel findings were loose
connections (180 defects in 300 panels). **High** (document read). Readings of 60–100 °C on a loose joint
under load are common in vendor case studies. **Low**

**Measurement caveats.**

| Caveat | Rule | Source | Confidence |
|---|---|---|---|
| Load | Scan at **normal circuit loading**; if not feasible, **≥ 40 % of nominal** is permitted; document the load | NFPA 70B:2023 7.4.4–7.4.6 (vendor reproduction) | **Medium** |
| Load scaling | Heating rises roughly with current squared, so ΔT measured at part load understates the full-load problem | NETA note to Table 100.18 (via Fluke); FLIR 17.3.5 ("think about the load situation") | **Medium** |
| Phase comparison | Even load gives a uniform pattern on all three phases; suspect a fault where one phase differs "considerably" from the other two; check the load with ammeters | FLIR manual 17.3.5, 17.5.4 | **Medium** |
| Emissivity | Bare, shiny copper/aluminium has a very low emissivity (about 0.03–0.05 polished) and reflects its surroundings, so it can read far too cold. Oxidation raises it unpredictably. Painted, insulated or taped surfaces read well (about 0.95). Measure on a high-emissivity spot of the joint (oxide, insulation, bolt head) and compare like with like | FLIR 17.5.1 (bare metal shiny, mirror-like details cannot be measured); IET EngX forum (values) | **Medium** (principle) / **Low** (values) |
| Reflections, sun, wind | A hot spot that moves when you change the viewing angle is a reflection. Sun can heat dark parts. Wind above about 10 mph (4.5 m/s) cools joints outdoors and hides faults | FLIR 17.5.1, 17.5.2; Fluke substation tips | **Medium** |
| Closed covers / IR windows | Thermography sees surfaces only, not through closed metal covers. Scan through IR windows (NFPA 70B 7.4.2: remove covers for line of sight unless suitable IR windows are fitted). Some windows are arc-tested (e.g. IEEE C37.20.7, 63 kA, vendor claim). The window absorbs part of the radiation, so set its transmission in the camera | NFPA 70B 7.4.2 (vendor paraphrase); Fluke CV401 datasheet; transmission rule from practice | **Medium** / **Low** (transmission) |
| Who | Qualified persons trained in thermography and in the equipment; findings documented with ΔT and reference | NFPA 70B 7.4.3, 8.4; NETA (via Fluke) | **Medium** |

**Is there an audible buzz?** Be honest in the case text.

- A loose bolted joint shows itself mainly as **heat**. Many loose joints make no sound. **Medium**
- Sounds that do occur: steady **buzzing** points to tracking (surface discharge, often with loose
  connections); erratic **popping or bursts** point to arcing (Messer, IRinfo 2013). Corona above 1 kV is
  mostly ultrasonic, a hiss or crackle close up, and "may go undetected when using only an infrared camera".
  At LV, a loose joint can sizzle or crackle as it micro-arcs (consumer and electrician sources). **Medium**
  (Messer) / **Low** (consumer sites)
- Loose metal parts can also vibrate at twice the mains frequency (100 Hz) from magnetic forces. That is
  basic physics; no source ties it to bolted joints. **Low**
- **Game wording:** "an unusual buzzing and crackling at the disconnector". The explanation says the noise is
  only a hint: the IR scan finds the cause, and the player never walks closer to listen. Do not claim the hum
  proves a loose bolt.

**Safe procedure.**

1. Inspect without contact and from outside the zone. At 24 kV stand on the ground at **≥ 1.5 m** from every
   live part (DGUV V3 § 7 DA Table 3; fail at DL 0.22 m). No climbing, no ladder. Non-contact IR outside the
   restricted approach boundary without opening covers needs no arc PPE (NFPA 70E, section 5). At LV use the
   IR window with the door closed. With covers open: arc PPE (APC 1, face shield) and ≥ 0.5 m (section 5).
   **High** (distances) / **Medium** (PPE)
2. Record the reading: hot point, reference phase, ambient, load, image. Classify it (NETA). **Medium**
3. **Report** to the control centre or supervisor and **mark** the device. A critical finding means repair
   "immediately", which means a **planned outage now**, not work on live parts. The control centre transfers
   or sheds load and switches. **Medium** (practice)
4. **Never tighten live.** Work on live active parts is forbidden unless § 8 applies (compelling reasons,
   written justification, live-working-trained staff, special tools) (DGUV V3 § 6(1), (2); EN 50110-1 6.3).
   A 24 kV joint cannot be reached inside DL anyway. **High**
5. **Isolate** with the five safety rules (section 4). For a disconnector: breaker or load-break switch open
   first, then the disconnector; earth **both sides**, because a disconnector is fed from both
   (*Switching*; *Replacing parts*). **High**
6. **Repair:** open the joint, clean the contact surfaces, replace overheated or annealed hardware (bolts,
   disc springs, contact fingers). Reassemble and tighten to the **manufacturer's torque** with a calibrated
   torque wrench. Restore. **Medium** (practice; torque values are manufacturer-specific, none given here)
7. **Re-inspect under load** after re-energising: ΔT back to the other phases, as in the NASA case. **Medium**

**Common wrong answers:** tighten it live with an insulated wrench; open the disconnector to stop the heat
(no load-break capability: arc); climb or walk closer to listen or get a clearer image; open the panel cover
for a better picture (C06); ignore it because the switch still works; only "keep monitoring" a > 15 K finding;
retighten without isolating both sides or earthing; reset the torque by feel; spray cooling or contact spray
on live parts. **Medium** (judgement from the rules above)

**Values for the game** (ΔT against the same point on the other phases, same load):

| State | ΔT vs similar | ΔT vs ambient | Action |
|---|---|---|---|
| Normal | < 1 K | (use the phase comparison) | none (uniform heat map) |
| Investigate | 1–3 K | 1–10 K | note it, check again (NETA "possible deficiency") |
| Warning | > 3–15 K | 11–40 K | plan repair |
| Critical | > 15 K (or the joint > 90 °C absolute) | > 40 K | repair immediately: outage |

- NETA lists whole kelvin. The game reads each band as starting just above the previous band's upper limit, so
  3 < ΔT < 4 K is warning (the safer side) and 0.x K is normal.
- The ambient column is for parts with no similar component to compare. Healthy phases under load sit a few
  kelvin above ambient; the phase comparison decides. The game may show "Investigate" as normal on the heat
  map; that is a simplification of NETA.
- Displayed reading: ambient **20 °C**, load **60 %** of rated. Reference phases L1 **28 °C**, L3
  **29 °C** (8–9 K load heating); loose joint on L2 **95 °C**. That gives ΔT **66 K** vs the warmer healthy
  phase (critical), **75 K** vs ambient, above the 90 °C design limit and the about 93 °C annealing point. A 60 % load is above the
  40 % minimum, and the finding gets worse at full load.
- Inspection distance: ≥ 1.5 m from any 24 kV live part, from the ground (interact `min_m` 1.5; a maximum
  of about 8–10 m keeps the joint several pixels wide on a typical camera, **Low**).
- **Game rule:** scan from ≥ 1.5 m on the ground with the camera; ΔT > 15 K is critical; the correct follow-up
  is "report, mark, request a planned outage, then isolate (five safety rules, earthed both sides) and
  retighten to torque, re-scan under load". Tightening live, opening the disconnector under load or
  approaching closer fails the step.

### Surface temperatures of equipment in normal service (C06, C12)

Basis for the thermographic camera's picture of everything in view (T-443). It describes healthy equipment, not a
finding. "Rise" is kelvin above the air temperature. "Read" means we read the text or the table, "extract" means only a
search result or a summary. **Limits are not typical values:** a standard's limit is the most a part may reach at
rated current on a hot day; healthy equipment at part load stays far below it. No source we found lists typical
values for a whole substation, so most typical values below are **estimates**.

**Limits (rated current, design):**

| Part | Rise limit | Source | Confidence |
|---|---|---|---|
| Transformer top oil / average winding | 60 K / 65 K | IEC 60076-2:2011 Table 1 | **Medium** (from memory, table not read) |
| Bolted joint, bare copper or aluminium, in air | 50 K (90 °C) | IEC 62271-1:2007 Table 3, item 2 (identical Indian edition, read) | **High** (2007); 2017 edition not read |
| Open contact, bare copper, in air (disconnector blade) | 35 K (75 °C); silver-coated 65 K | Same, item 1 | **High** (2007) |
| HV switchgear enclosure: touched in normal operation / need not be touched | 30 K / 40 K | Same, item 9 | **High** (2007) |
| LV assembly, outside: metal / insulating surface | 30 K / 40 K (10 K more if it need not be touched) | IEC 61439-1 table, reproduced by ABB (1SDC007110G0203, Table 7.1, read) | **High** (reproduction) |
| LV assembly: terminals for external insulated conductors | 70 K | Same | **High** (reproduction) |

**Measured or derived typical values:**

- **Oil transformer.** A 500 kVA, 20/0.4 kV oil transformer with its full losses, in air of 24.5 °C, ended at **77 °C top oil
  and 65 °C bottom oil** (rise 52 K and 40 K), measured by thermography on the tank (Abdali et al. 2023, Tables 4 and
  6, read). At 60 % load the top-oil formula of IEC 60076-7 (exponent 0.8, load loss 4 to 10 times the no-load
  loss, our assumptions) gives a factor of 0.50 to 0.56: about **28 K at the top and 21 K at the bottom**. **High**
  (measurement), **Medium** (conversion)
- **Radiators** follow the oil: warm at the top, cooler at the bottom, all alike. A cold one means that no oil flows
  through it (Fluke, *transformer infrared inspection*, summary read). **Medium**
- **Bare conductors and joints.** Heating grows with about the square of the current, so 60 % load gives
  0.36 to 0.44 of the full-load rise: at most about 20 K for a joint at its limit of 50 K. Sound parts are
  designed below it and outdoor air cools them: **5 to 10 K**. A good joint is as warm as the conductor beside it or
  only slightly warmer. **Medium** (derived), **Low** (exact value)
- **Insulated cable.** A 2500 mm² XLPE cable in air at 2900 A had a surface of 50 to 51.5 °C (simulation fitted to an
  experiment, COMSOL paper, read); in a room of about 20 °C, our assumption, that is 30 K, and at 60 % load about
  **11 K**. **Low** (one very large cable)
- **Closed enclosures.** The heat source is inside and the door shows little of it. "If you find an abnormally high
  temperature on the outside surface", the inside is usually much hotter (Fluke, extract). A few kelvin on the
  door is an estimate. **Low**
- **Insulators, instrument transformers, arresters** carry little or no load current, so they stay within a few
  kelvin of the air. Fluke describes an arrester part 10 K warmer than the rest as a sign of a fault (extract).
  No table of normal values was found (the Chinese guide DL/T 664 is paywalled). **Low**
- **People.** Skin about 32 °C, clothing and hair about 29 °C in air of 20 °C (University of New South Wales, summary
  read). Thick protective clothing is cooler outside (estimate). **Medium**
- **Fire.** The steady part of a small open flame is about **800 K** above the air, the visible tip about 320 K
  (McCaffrey, NBSIR 79-1910, gas burner of 14 to 58 kW, read). In Sandia's cabinet fire tests the room air outside the
  plume stayed mostly below 150 °C (NUREG/CR-4527, extract). **High** (flame), **Low** (smoke from a cabinet)
- **Clear sky:** about **-50 to -60 °C** (Testo pocket guide, read). Under thick cloud it is much closer to the air
  temperature; "10 K below the air" is an estimate. **High** (clear) / **Low** (cloud)

**After switching off.** Heat stays for a while and nothing jumps to cold.

- In the transformer test above the top oil needed about 5.5 hours for the first 63 % of its rise (read from its
  Table 4). Cooling is about as slow, so the tank is still clearly warm hours later. IEC 60076-7 is usually
  quoted with 3 to 3.5 hours (extract). **Medium**
- Bare bars and conductors 10 to 20 mm thick: about **20 to 30 minutes** for 63 % in calm air (our calculation,
  10 W/m²K), so close to air temperature after 1 to 1.5 hours, sooner in wind. Cables and closed panels: one to several
  hours. **Low** (estimate)

### What a thermographic picture must not teach (C06, C12)

| Wrong idea | Fact | Source | In the game's picture |
|---|---|---|---|
| "Cool means dead" | The camera shows temperature, **never voltage**. A live part without load has no heat from current. A warm part can be switched off and still cooling. Only the test with a voltage detector proves the absence of voltage (section 4) | Physics; EN 50110-1 6.2 | No colour, mark or text may say live or dead. Switching off changes nothing at once: keep the picture as it was for the whole run. One line in the viewfinder: "Shows heat, not voltage" |
| "The camera looks into the cabinet" | It sees surfaces only. Metal is opaque to it | FLIR (summary read); Fluke (extract) | A closed door is one even, slightly warm surface. No warm spot in the shape of what is behind it |
| "A pane of glass is no obstacle" | Ordinary glass blocks thermal radiation: the camera reads the glass and reflections in it | Testo pocket guide, *Measurements on glass* (read) | Panes, screens and clear face shields are opaque, at their own temperature |
| "The number is always right" | Bare shiny metal emits little and mirrors its surroundings, so it reads false, outdoors mostly **too cold** because it mirrors the sky. Testo's example is a galvanized gutter that looks colder than the wall at the same temperature | Testo (read); FLIR table (read): polished aluminium 0.04-0.06, oxidized copper 0.6-0.8, paint 0.92-0.94, glazed porcelain 0.92 | Draw bare metal a little cooler and with a slight shimmer that depends on the angle; painted, ceramic and plastic surfaces even. No false hot spot |
| "The blue sky is part of the scene" | A clear sky reads far below zero | Testo (read) | Always the darkest colour, below the scale, without a number |
| "Every warm part is faulty" | Transformers, loaded conductors, contactors and lamps are warm in normal service. Compare like with like under the same load | FLIR and Fluke (section above) | Equal parts have equal colours; no automatic alarm and no "hottest point" mark outside a station's own reading |

- A picture of the whole site must not show a station's fault before the station does: draw every part with its
  healthy value until the station's own reading takes over. **High** (game rule, not a source)
- No reading in the picture allows anyone to go closer. The distances of section 1 stay. **High**

### Values for the camera's picture of the whole site (C06, C12)

Rise over the air temperature at about **60 % load**, dry and calm, without strong sun. "Look": **even** = high
emissivity (about 0.9), show the full rise; **dull** = weathered metal (about 0.6 to 0.8), show about 0.7 of the rise; **shiny** =
bare or galvanized metal (about 0.1 to 0.3), show about the air temperature with a slight shimmer, slightly colder
under an open sky. The emissivities come from the FLIR and Testo tables (read), the simple factors are game values.

| Component | Rise (K) | Plausible range (K) | Look | Note | Basis |
|---|---|---|---|---|---|
| Transformer tank, bottom | 21 | 15-30 | even | even change up to the top | derived |
| Transformer tank, top and cover | 28 | 20-40 | even | warmest large surface on the site | derived |
| Radiators, top / bottom | 26 / 18 | 15-40 | even | all alike, warm at the top | derived / estimate |
| Transformer bushing (porcelain), foot / top | 12 / 6 | 3-20 | even | warmed by the oil below | estimate |
| Bushing terminal | 9 | 5-20 | dull | three phases alike | estimate |
| Bare conductor, busbar, dropper | 6 | 3-15 | dull | three phases alike | estimate |
| Good bolted joint | 8 | 4-20 | even | read on oxide or bolt head; three phases alike | estimate, below the 50 K limit |
| Disconnector blade / contact | 7 / 9 | 4-14 | dull | three phases alike | estimate |
| Porcelain or polymer insulator | 0.5 | 0-1 | even | almost air temperature | estimate |
| Current transformer housing | 3 | 1-5 | even | carries the load current | estimate |
| Voltage transformer housing | 2 | 1-3 | even | does not depend on the load | estimate |
| Surge arrester | 0.5 | 0-2 | even | same over its whole length | estimate |
| Closed MV switchgear, SF6 bay housing | 2 | 1-5 | even | front only, no pattern of the inside | estimate |
| Closed LV panel, door / top and vents | 3 / 5 | 1-10 | even | same | estimate |
| Behind an open LV panel: back plate, wiring duct | 6 | 3-10 | even | only with the door open | estimate |
| Behind an open LV panel: breakers, terminals | 15 | 8-30 | even | equal parts alike | estimate, below the 70 K limit |
| Behind an open LV panel: contactor coil | 25 | 15-40 | even | also without load current | estimate |
| Insulated power cable | 8 | 4-15 | even | constant along its length | estimate |
| Control kiosk, outside | 1 | 0-3 | even | | estimate |
| Screen / indicator lamp / floodlight housing | 10 / 5 / 20 | 5-40 | even | screen content is invisible | estimate |
| Part without load current or switched off for hours | 0 | 0-1 | as its material | **not a proof of being dead** | physics |
| Steel structure (painted / galvanized) | 0 / 0 | 0-2 | even / shiny | | physics |
| Fence | 0 | -2-0 | shiny | | estimate |
| Gravel, concrete | 1 | -2-5 | even | sun: see the weather values | estimate |
| Sky, clear | -70 | -80 to -60 | darkest colour | no number | Testo (read) |
| Skin / clothing | 12 / 9 | 10-14 / 3-9 | even | at 20 °C air; skin is 32 °C, not a fixed rise | read |
| Arc-rated suit, helmet, face shield | 4 | 2-8 | even | the face is not visible behind the shield | estimate |
| Flames of a cabinet fire | 800 | 300-900 | brightest colour | above the scale, no number | read |
| Hot smoke, near the fire / drifting | 80 / 15 | 5-150 | soft edges | thin smoke lets warm shapes through, thick smoke does not | estimate |
| Cabinet around a fire | 60 | 20-200 | even | grows over minutes, hottest at the top | estimate |

- **Scale:** from 10 K below to about 40 K above the air temperature, everything outside in the darkest or brightest colour. A
  scale up to a flame would make all equipment look alike. A station's own reading keeps its own scale. **Medium**
  (judgement)
- **Weakest values:** closed fronts, cables, bushings, everything behind an open panel, lamps and smoke. They are
  plausible, not measured: show colours without numbers outside a station's own reading.

## 6. Instrument transformers

- **CT:** never open-circuit an energised secondary. Dangerous voltages appear and the core saturates.
  Short-circuit the secondary with the test-terminal links **before** removing a meter or relay. (IEC 61869-2
  context; common utility practice.) **High** (practice), clause not cited.
- **VT:** never short-circuit the secondary. Fuse-protected; isolate primary/secondary fuses before work.
  **High** (practice).

## 7. Proving the voltage detector (live-dead-live)

Test the detector on a known live source (or the proving unit) **before** use, test the isolated parts on all
poles/phases, then test the detector again **after** use. Otherwise a failed detector reads "dead". Required by
the detector standards and EN 50110-1 6.2.4 practice. DGUV-I 203-001 explains the same. **High** (principle);
exact clause wording not checked.

## 8. Rescuing a person in contact with a live part (C10)

Main source: **DGUV Information 203-001** *Sicherheit bei Arbeiten an elektrischen Anlagen* (October 2015),
chapter 1 (1.1–1.6), full text read. Its AC table reproduces DIN IEC/TS 60479-1 (VDE V 0140-479-1):2007-05,
the German edition of IEC/TS 60479-1:2005.

| Rule | Source (read) | Confidence |
|---|---|---|
| **Do not touch** the casualty while the current may still flow. The first aider must never become part of the casualty's circuit. "Self-protection first": interrupt the current in every case. | DGUV-I 203-001, 1.3 | **High** |
| **LV order:** interrupt the circuit the casualty is in: pull the plug or switch the equipment off; if that does not work, switch off the **main fuse / main switch**. Only if that fails, pull the casualty away **without touching them directly**, using insulating objects (clothing, blankets and similar), without endangering yourself. Extra care in wet places; then treat the casualty on an insulating spot. | DGUV-I 203-001, 1.3 | **High** |
| **Game item for the last resort:** a *dry wooden broom* (pool item `wooden_broom`, `electrical: insulating`) stands for DGUV's "insulating objects (clothing, blankets and similar)". The game never rewards it while the main switch can be reached; conductive items (metal tape, aluminium ladder, metal extinguishers, `electrical: conductive`) put the rescuer in the circuit and count as an electrocution. | DGUV-I 203-001, 1.3 (the rule); the broom is a game choice within "and similar" | **High** (rule), game choice (object) |
| **HV (24 kV):** keep at least **5 m** away (outdoors **up to 20 m**) because of step voltage around the accident site. Call 112 and the installation operator (say "high-voltage accident" and the exact location). Skilled staff switch off and release the area (and earth it; see § 4); only then first aid starts. Rescue from the danger area is done by skilled staff. | DGUV-I 203-001, 1.3 | **High** |
| After the casualty is free of the current: check consciousness and breathing. Shout for help and have an **AED** fetched. Unconscious and not breathing normally: call **112** and start CPR at once, **30 compressions : 2 breaths**, using the AED as soon as it arrives (CPR in 2-minute cycles between analyses, compressions resumed straight after a shock). Breathing normally: recovery position, call 112, keep warm (rescue blanket). | DGUV-I 203-001, 1.3 (algorithm graphic) and 1.4; it follows the ERC basic life support guidelines | **High** |
| **Every** electrical accident needs a **prompt medical check, even after a brief "Wischer"** (contact < 0.3 s) and even if the person soon feels better: about 20 % of reported accidents showed current-related ECG changes and about 3 % atrial fibrillation; the person often does not feel the arrhythmia, and only an ECG finds it. The doctor takes a 12-lead ECG (with monitoring if needed). A **long current flow from "sticking" (*Klebenbleiben*)** is listed as an indication for **inpatient** monitoring, as are unconsciousness, ECG changes, chest pain or shortness of breath, contact burns and heart disease. So a C10 casualty goes to hospital even if they say they are fine. | DGUV-I 203-001, 1.2, 1.3 and 1.5 (decision scheme after Searle et al., *Dtsch Arztebl* 2013;110(50):847–53) | **High** |
| Burns: cover with a sterile dressing. Leave clothing that is burnt into or stuck to the skin. Cool only single, small, very painful burns, with water that is not ice-cold; never cool large areas or the whole body (hypothermia). Life-saving measures come first. British sources cool for longer, and burning clothing has its own rules: see *Burning clothes and burns: first aid*. | DGUV-I 203-001, 1.3 | **High** (cooling: **Medium**, sources disagree) |

**Why the casualty cannot let go.** With 50 Hz AC through the hand, the flexor muscles contract and keep the
grip closed (*Klebenbleiben*). This lengthens the contact and can tear muscles and tendons (DGUV-I 203-001, 1.2).
IEC 60479-1 defines the **threshold of let-go** as the "maximum value of touch current at which a person holding
electrodes can let go of the electrodes". The **threshold of immobilization** is the current at which the person
"cannot move voluntarily, as long as the current flows" (IEC 60479-1:2018, 3.2.3 and 3.2.4, definitions read in
the iTeh sample; clause 5.5 *Threshold of let-go* is listed in the table of contents, but its text is not in the
sample). In the AC time/current zones, zone **AC-3** (above curve **b**) means strong involuntary muscle
contraction, difficulty breathing and reversible heart effects, and "immobilization (muscle cramp) can occur"
(DGUV-I 203-001, 1.2, table from IEC/TS 60479-1). The 2005 edition **lowered curve b from 10 mA to 5 mA**
(IEC/TS 60479-1:2005, foreword, list of changes; read in the iTeh sample). Curve b is time-dependent: it rises
for short durations (about 200 mA at 10 ms and about 5 mA beyond roughly 6 s, per the EMF-Portal summary, seen
only as a search extract; the figure itself was not read). The MSD/Merck
Manual (professional edition, reviewed August 2024) gives "about 15 mA" AC let-go current for an average 70 kg
person. That is a typical value; the IEC limit is a conservative one.

- **Value for the game: let-go / immobilization from 5 mA AC** (conservative, long duration).
  **High** that 5 mA is the curve-b value of the 2005 edition; **Medium** on how curve b runs over time.
- At 460 V the body current is far above these values. Rough estimate: 460 V across a hand-to-hand or
  hand-to-feet body impedance of the order of 1 kΩ gives **hundreds of mA**, well into AC-4, where ventricular
  fibrillation becomes likely. **Low** for the number (derived; the IEC 60479-1 impedance tables were not read).
  The qualitative point, that the casualty cannot let go and may go into cardiac arrest, is **High**.
- DC is different: with DC a single convulsive contraction often throws the person away instead of holding
  them (MSD/Merck Manual; DGUV-I 203-001, 1.2: DC causes a twitch on make and break, and a cramp only at
  higher currents). The game's 460 V is AC, so "stuck" is the right picture.

**Visible and audible signs: what the game may show.**

| Effect in the game | Realistic? | Basis |
|---|---|---|
| Casualty **rigid and clenched** on the part, hand closed around it, cannot answer or call out properly | **Realistic.** Sustained cramp, immobilization, difficulty breathing | DGUV-I 203-001, 1.2 (AC-3, *Klebenbleiben*); IEC 60479-1 3.2.4 |
| Strong **trembling** of the stiff body | **Acceptable stylisation.** The sources describe a sustained cramp, not shaking; a fine tremor helps the player read "current is flowing" | No source describes it; game choice |
| Wild **flailing or convulsions**, body thrown back and forth | **Exaggerated** for AC contact. A single throw-off jerk fits DC or the first instant of contact | MSD/Merck Manual (AC tetany vs DC single contraction) |
| **Continuous showers of sparks** at the hand | **Exaggerated.** No read source describes sparking during a steady body contact at LV. Visible damage is a contact burn (*Strommarke*) at the entry and exit points when a lot of energy flows. An arc flash is a different accident (burns, mainly HV or short circuits) | DGUV-I 203-001, 1.1–1.2 |
| A **single small flash or spark** at the moment of contact or release | **Plausible**, but no read source quantifies it | Game choice, **Low** |
| Loud **electrical buzz** from the casualty | **Not realistic** as a body sound; current through a body makes no sound you could rely on. The equipment hum (the panel or the transformer) is real. Use a buzz only as a stylised audio cue | Game choice, no source |
| After isolation: casualty **collapses**, unconscious or not breathing, or awake and dazed | **Realistic.** Both outcomes are possible; cardiac arrest needs CPR and an AED, and an awake casualty still sees a doctor | DGUV-I 203-001, 1.3, 1.5 |

Other sources checked: ERC Guidelines 2025 *Special Circumstances in Resuscitation* (Resuscitation 2025;215
Suppl 1:110753), full text searched, has **no electrocution-specific section**. Use the standard BLS/AED
sequence above. MSD/Merck Manual: "The first priority is to break contact between the patient and the current
source, often by shutting off the current." That agrees with DGUV.

Sources for § 8 (listed here so this section stands on its own):

- DGUV Information 203-001 (BGI 519), October 2015, chapter 1, full text read:
  <https://publikationen.dguv.de/widgets/pdf/download/article/284>. The DGUV FB Erste Hilfe leaflet
  *Stromunfall* (2016), which it cites for 1.5, returned 404 at the URL given there
  (`dguv.de/medien/fb-erstehilfe/de/pdf/stromunfall-2016.pdf`), so it was not read.
- IEC/TS 60479-1:2005 *Effects of current on human beings and livestock – Part 1: General aspects*, foreword
  and table of contents (iTeh sample):
  <https://cdn.standards.iteh.ai/samples/12593/07ceffde29e14493ba3bbf46cb63739a/IEC-TS-60479-1-2005.pdf>
  (full text paywalled)
- IEC 60479-1:2018 (edition 1.0, 2018-12), 3.2.1–3.2.5 and table of contents (iTeh sample):
  <https://cdn.standards.iteh.ai/samples/102053/a6ad398bc8e94fc29370ca887ba3cb16/IEC-60479-1-2018.pdf>
  (clause 5 paywalled)
- MSD/Merck Manual Professional, *Electrical Injuries* (D. P. Runde, reviewed August 2024):
  <https://www.merckmanuals.com/professional/injuries-poisoning/electrical-and-lightning-injuries/electrical-injuries>
- EMF-Portal (RWTH Aachen), *Background information for limit values* (seen only as a search extract; the page
  refused automated access):
  <https://emf-portal.org/en/cms/page/home/more/electrical-injuries/background-information-for-limit-values>
- C. Lott et al., *European Resuscitation Council Guidelines 2025 Special Circumstances in Resuscitation*,
  Resuscitation 215 (2025) 110753, doi:10.1016/j.resuscitation.2025.110753; full text searched, no section on
  electrical injury.

## 9. Access to restricted electrical areas

- Only **skilled persons** (EN 50110-1 3.2.5; DE *Elektrofachkraft*) or **instructed persons** (3.2.6;
  *elektrotechnisch unterwiesene Person*) work in electrical operating areas. **Ordinary persons** (3.2.7)
  enter only under the supervision of one of them. **High**
- Closed electrical operating areas are locked. Mark them with the warning sign **ISO 7010 W012 "Warning;
  Electricity"** plus "Hochspannung – Lebensgefahr" signage. Mark working areas with barriers, chains or
  flags (DGUV-I 203-016: rope barrier at about 1.1 m height). **High**

## Emergencies

One emergency per run, handled from the control kiosk. Switching on the 24 kV network is decided by the network
operator's control centre (*Netzleitstelle*); the player reports, reads indications and acts only as instructed.
Real thresholds come from the nameplate, the protection settings and the operator's instructions.

### Transformer overtemperature

| Value / rule | Condition | Source | Confidence |
|---|---|---|---|
| Top oil 105 °C, hot-spot 120 °C (normal cyclic); 115 °C / 140 °C (long-time emergency); 115 °C / 160 °C (short-time emergency) | Oil-immersed transformer, loading limits | IEC 60076-7:2018 clause 7 limits table, via Alliander | **Medium** (paywalled) |
| Rise limits 60 K top oil, 65 K average winding, 78 K hot-spot (98 °C at 20 °C ambient) | Rated power, design limit | IEC 60076-2:2011 Table 1 | **Medium** (from memory) |
| Thermometer contacts: alarm **≤ 85 °C**, trip **≤ 95 °C** (top oil) | Oil distribution transformer, two-contact thermometer / DGPT2 relay | Schneider Electric FAQ FA269606 | **Medium** (manufacturer) |
| Winding alarm 140 °C, trip 150 °C | Cast-resin dry type, class F, PTC/PT100 | Schneider Trihal FAQ FA327260, Bowers manual (search snippets) | **Low** |

- Acknowledge, read top-oil/winding temperature and trend at the panel, check the station ventilation. Fans
  exist only on ONAF units; most 24 kV/LV kiosk transformers are ONAN (no fans, no pumps), so the levers are
  load and ventilation. **Medium** (practice)
- Reduce load only as agreed with the control centre (shed LV outgoing feeders). Never bridge, block or
  repeatedly reset the trip contact. **Medium** (practice)
- Do not enter the transformer cell while it is energised (live bushings, hot tank). A Buchholz, pressure-relief
  or DGPT2 gas/pressure trip means an internal fault: no re-energising until the operator has tested it. **Medium**

### Feeder protection trip (earth fault, E02)

- 50N/51N are IEEE C37.2 device numbers (DE: *IE>>*, *IE>*). Most German 20 kV networks are **resonant
  earthed** (*gelöschte Netze*): a single earth fault normally gives an alarm and the network keeps running while
  the fault is located; a trip points to a low-impedance earthed network, a double earth fault or a short circuit.
  Label the game event so it fits (e.g. "earth-fault trip, low-impedance earthed"). **Medium** (VDE; Hofmann)
- Read and record relay flags and the fault record (time, stage, phase, current) **before** reset; report to the
  control centre. **Medium** (practice)
- No manual reclose on own initiative. Auto-reclosure is used mainly on overhead lines, rarely on cable feeders;
  any test re-energisation is ordered by the control centre. **Medium** (practice)
- A tripped feeder is **not** safe: it can be back-fed (ring open point, PV/generation). Before inspection or
  work apply the five safety rules (section 4). **High** (EN 50110-1 6.2)

### SF6 low-pressure alarm (24 kV gas-insulated switchgear, E03)

| Value / rule | Condition | Source | Confidence |
|---|---|---|---|
| About 5 × heavier than air (6.07 kg/m³), collects in cellars, cable trenches, shafts | Gas release | DGUV-I 213-013 3.2.1, 3.3.3 | **High** |
| > 19 vol % SF6 lowers O2 below 17 vol %; workplace limit 1 000 ml/m³ | Asphyxiation / exposure | DGUV-I 213-013 3.3.2, 3.3.3 | **High** |
| Pure SF6 non-toxic; arc products (SOF2, HF, SO2, metal fluorides) toxic, smell of rotten eggs | After switching arcs or an internal arc | DGUV-I 213-013 3.2.2, 3.3.1, 3.3.4 | **High** |
| Leave the room and connected rooms below; re-enter only after thorough ventilation or with isolating breathing apparatus; measure O2 if in doubt | Gas alarm, leak or arc products | DGUV-I 213-013 3.6.1, sign in 3.4 | **High** |

- Stage 1 (alarm/refill): keep operating normally, report, specialist refills. Stage 2 (minimum functional
  pressure, lockout): **do not operate** the panel (insulation and interruption no longer assured); the control
  centre isolates it from the remote ends. IEC 62271-1 defines alarm and minimum functional pressures. Many
  24 kV ring-main units are sealed for life with a ready/not-ready gauge only, and behaviour is
  manufacturer-specific. **Medium**
- SF6 recovery, refilling, repair and decommissioning only by certified persons: Regulation (EU) 2024/573
  Art. 10 with Implementing Regulation (EU) 2025/627 (replaces 2015/2066; DGUV-I 213-013 still cites the repealed
  517/2014). New MV switchgear ≤ 24 kV with SF6 is banned from 1 Jan 2026 (Art. 13); existing gear may be
  operated and serviced. **Medium** (secondary: UBA, Commission act)

### Fire or smoke in a 460 V LV panel (E04)

| Extinguishing agent | LV ≤ 1 kV live | HV ≤ 30 kV live | Source / confidence |
|---|---|---|---|
| CO2 extinguisher (EN 3) | **1 m** | 3 m (2 m under supervision of a skilled or instructed person) | DIN VDE 0132:2018 Table 8. **High** |
| Powder (BC) | 1 m; only with operator consent; residue conductive, avoid on relays/electronics | 3 m; ABC powder: de-energised only | Table 7. **High** |
| Water / foam extinguisher | 1 m **only** if it meets EN 3-7 clause 9 (marked); otherwise de-energised only | De-energised only (unless type-tested for HV) | Tables 5, 6. **High** |
| Approach when exploring/rescuing | 1 m | 3 m (up to 110 kV) | Tables 2, 3. **High** |

- Raise the alarm (112, site alarm), warn others, get out first. Fight only an incipient fire if escape stays
  open. **Medium** (ASR A2.2 practice)
- Isolate the panel upstream: arcs generally stop only when switched off (DIN VDE 0132 5.1.4 Note 2). LV
  switching by skilled or instructed persons (5.2.2); HV switching only by the responsible person (5.3.2). **High**
- CO2 is harmful from 5 vol % and life-threatening from 8 vol %: leave a small kiosk after discharge (Table 8
  notes). Do not re-enter smoke; ventilate before entry without breathing protection (7.3). Re-energising only by
  the responsible person (7.7). Brief the fire brigade (4.5, 5.1.2). **High**
- Game rule: CO2 at ≥ 1 m is the correct choice; water or foam on the live panel fails the step.

### Cabinet fire on live LV equipment, put out with CO2 (C11)

C11 is a route case, not an emergency: a small fire in an outdoor 460 V / 240 V cabinet in the yard. The DIN VDE
0132 distances in the table above still apply (CO2 **1 m** up to 1 kV). This subsection adds the order of actions
and how to use the extinguisher.

| Value / rule | Condition | Source | Confidence |
|---|---|---|---|
| Order: stay calm, warn people nearby, call the fire brigade (alarm call point or **112**), fight only an **incipient fire with no danger to yourself**, get out if you are at risk or the fire spreads | Any workplace fire | DGUV-I 205-039 (2021) "Verhalten im Brandfall"; same text in DGUV-I 205-025 (2016) | **High** |
| Isolate upstream before or while fighting the fire: arcs generally stop only when the supply is switched off. LV switching may be done by skilled or instructed persons | Fire on electrical equipment ≤ 1 kV | DIN VDE 0132:2018 5.1.4 Note 2, 5.2.2 (see the 460 V panel fire subsection) | **High** |
| Keep treating the cabinet as **live** after switching off. It is dead only after the five safety rules, including verifying that no voltage is present (back-feed is possible) | Isolation done by the trainee, not proven | EN 50110-1:2023 6.2 (section 4) | **High** |
| Minimum distance **1 m** for an EN 3 CO2 extinguisher marked "up to 1000 V, 1 m" | Live LV equipment | DIN VDE 0132:2018 Table 8; DGUV-I 205-034 (2019) ch. 5 and ch. 10 (quoting ASR A2.2) | **High** |
| Effective range about **1–1.5 m** (2 kg, at least 7 s discharge) or **1.5–2 m** (5 kg, at least 13 s) | Portable CO2 extinguisher at +20 °C | DGUV-I 205-034 ch. 5 Table 3 (values given as "approximately"; table read, see § CO2 extinguisher reach and LV distance (E04)) | **High** (the value) / **Medium** (how it is measured) |
| Aim at the **seat of the fire** (the burning material), not at the flames: aim low at the base and sweep from side to side | Any portable extinguisher | DGUV-I 205-039 ("Die Flammen nicht direkt löschen, sondern das Brandgut"); OSHA eTool *Portable extinguishers – Use* (PASS: aim low, sweep at the base) | **High** |
| Discharge in **bursts** (*stoßweise*), using only as much agent as needed, and keep some in reserve in case the fire re-ignites. Use several extinguishers at the same time, not one after another | Portable extinguishers, general rule | DGUV-I 205-039 | **High** |
| Exception for CO2 indoors: in a room, empty the **whole** extinguisher, standing upright, then leave quickly and close the door. Fight liquid fires without stopping the discharge, or they re-ignite | CO2 in rooms (E04 kiosk), class B fires | DGUV-I 205-034 ch. 5, ch. 7 "Löschen im Raum" | **High** |
| **Outdoors** CO2 disperses very quickly: it works best in closed rooms. Watch the wind direction and keep enough distance, so attack with the wind behind you, from the windward side | Outdoor cabinet, wind | DGUV-I 205-034 ch. 5 ("Im Freien … verflüchtigt sich CO2 sehr schnell"); DGUV-I 205-039 ("Windrichtung beachten"). "With the wind behind you" is our reading of "observe the wind direction" | **High** (dispersion) / **Medium** (wind-behind wording) |
| Do not touch the discharge horn or the agent: it comes out at about **−79 °C** (cold burns) | CO2 extinguisher | DGUV-I 205-034 ch. 2, ch. 5; OSHA eTool | **High** |
| After the fire is out: **do not leave, keep watching** for re-ignition and step back. If it flares up again, repeat aim and sweep. Leave if the extinguisher is empty and the fire is still burning | After extinguishing | DGUV-I 205-039 ("Auf Wiederentzündungen achten! Brandstelle nicht verlassen, sondern beobachten!"); OSHA eTool | **High** |
| Do not hang a used or partly used extinguisher back in its place: it must be refilled and checked | After use | DGUV-I 205-039; DGUV-I 205-034 ch. 5 | **High** |
| Re-energising only by the responsible person; brief the fire brigade when it arrives | After the fire | DIN VDE 0132:2018 7.7, 4.5, 5.1.2 | **High** |

- CO2 puts the fire out by pushing away the oxygen (DGUV-I 205-034 ch. 5) and leaves no residue. Outdoors the
  gas blows away within seconds, so hot parts can light again. That is why watching for re-ignition and keeping
  agent in reserve matter more in C11 than indoors. **Medium** (inference from the cited mechanism and the
  re-ignition rules)
- How long to keep watching: no source gives a time. The rule is to stay until the fire brigade or the responsible
  person takes over (DGUV-I 205-039). Any watch time in the game is a game choice. **Low** for any specific number
- Sources disagree on bursts. DGUV-I 205-039 says bursts for extinguishers in general. DGUV-I 205-034 says empty a
  CO2 extinguisher completely in a room, and discharge without stopping on liquid fires. A cabinet fire outdoors
  is a solid/electrical fire, not a room flood, so use **controlled bursts aimed at the base, with agent kept in
  reserve**. Do not penalise a continuous discharge as unsafe.
- Do not open the cabinet door to look inside: fresh air feeds the fire and you are exposed to live parts. The
  pool already teaches this in E04. **Medium** (practice; no clause found that states it for cabinets)

**How C11 differs from E04.** E04 ("Smoke from a 460 V panel") is an emergency. It is set off by an alarm at the
control kiosk (`control_room`, effect `smoke`), runs against the emergency clock, and its decision is **what to
do first** (alarm, then isolate, not open the door). It ends with **leave the small room after discharge**,
because indoor CO2 is harmful from 5 vol % (DIN VDE 0132 Table 8 notes; DGUV-I 205-034). C11 is a route case at
an open-air yard cabinet with visible flames. It teaches **how to extinguish**: choose CO2 over water, stand
between the minimum distance and the effective range (1–2 m), keep the wind behind you, aim at the base in
bursts, then watch for re-ignition and keep the cabinet treated as live. Suggestion for the executor: use
**240 V** (an auxiliary/lighting cabinet) for C11, so that it differs from E04 in station, voltage and the
decision taught. The 1 m minimum is the same at both voltages; the upper limit depends on the extinguisher
size (E04: 2 kg in the kiosk, 1–1.5 m; C11: 5 kg in the open yard, 1–2 m).

**Heat near the fire and burning clothes (C11, T-379).** How close may a worker in normal or arc-rated workwear get
to a small cabinet fire, and can the clothes catch fire? First aid is in the next section. We found **no** standard or DGUV text that gives a
distance in metres for this. Sources give heat flux (kW/m²); the distances below are estimates and game values.

| Value / rule | Condition | Source | Confidence |
|---|---|---|---|
| Bare skin tolerates up to about **2.5 kW/m²** for 30 min or longer; above that the time to a burn falls quickly. A 2024 revision text for NFPA 502 lowers the limit to **1.7 kW/m²** | Radiant heat on skin during escape | Gann & Bryner, NFPA *Fire Protection Handbook* chapter (NIST copy); NFPA 502 second-revision report, SR-10. ISO 13571 is paywalled, not read | **Medium** |
| Severe pain after 45 s at 2, 27 s at 3, 18 s at 4 and 13 s at 5 kW/m²; second-degree burn after 187, 92, 57 and 40 s. So **2.5 kW/m² hurts after roughly 30–45 s** (interpolated), which does not fit the "30 min" above: use the shorter time | Bare skin | NOAA *Thermal Radiation Levels of Concern* (table from FEMA/DOT/EPA 1988) | **High** (table) / **Medium** (interpolation) |
| EN ISO 11612 workwear: 5 min at **1.5 kW/m²**, 3 min at 2.0 kW/m²; avoid **2.5 kW/m²** and more unless the clothing keeps an air gap | Loose fit; tests with 12 firefighters | Heus et al., *Biology* 2022, 11(8), 1222 | **High** (for this clothing; not tested for arc-rated clothing as such) |
| Peak heat release of a closed 0.34–1.42 m³ enclosure: **25–50 kW** (75th percentile), **200 kW** (98th). Up to 0.34 m³: 15 and 45 kW | Nuclear-plant cabinets, default fuel load. The C11 cabinet is about 1.1 m³ | NUREG-2178 Vol. 1 (2016), Table 4-2 | **High** (table) / **Medium** (applied to a yard cabinet) |
| **Estimate:** 2.5 kW/m² is reached at about **0.7–0.8 m** for 50 kW, 1.0–1.1 m for 100 kW and **1.4–1.6 m** for 200 kW | Point source q = χQ/(4πr²), χ = 0.3–0.4, r from the source; no wind. Rough this close to the flames | Own calculation; model as in NUREG-2178 Vol. 1, Eq. 5-18, which puts the source at the edge of the enclosure | **Low–Medium** (estimate) |
| Clothing can be ignited by **nearby flames**; clothing that could melt, or ignite and keep burning, is not allowed where there is a flame or arc hazard | Electrical work (US rule, comparison) | OSHA 1910.269 Appendix E | **High** |
| Flame-resistant clothing is meant for **occasional, brief contact with small igniting flames**, not for standing in a fire | EN ISO 14116 | Scope of the withdrawn 2008 edition (BSI page). Current edition, EN ISO 11612 and ISO 15025 are paywalled, not read | **Medium** |
| Arc-rated material **can ignite**: the box test allows it to go on burning for at most **5 s**; the open-arc test sets no limit | IEC 61482-1-2 / IEC 61482-1-1 | DGUV-I 203-077 (2020), annex A 2 | **High** (as reported by DGUV) |
| **CO2 on a person is allowed** and better than a fire blanket. Do not hold the jet on one spot (frostbite, about −70 °C); in a room, leave and ventilate afterwards | CO2 extinguisher at hand | DGUV FBFHB-006, section 3 | **High** |

**Game values for C11** (body surface to the **visible flames**, while the fire burns):

- **How the distances fit together:** the flames reach **0.22 m** in front of the cabinet, and the extinguishing
  distance (1.0 m) is measured from the cabinet. At the closest allowed position the trainee is therefore
  **0.78 m** from the flames, so the heat warning must stay below 0.78 m.
- **Heat warning: 0.7 m** (0.92 m from the cabinet). **Game value**, supported by the estimate: at 50 kW about
  1.4–1.9 kW/m² arrive there if the source is at the cabinet front, and 2.4–3.2 kW/m² if it is at the front of the
  flames, so roughly where bare skin starts to hurt within about 30 s. It is not a safe limit for a larger fire.
- **Clothes catch fire: 0.15 m.** **Game value**, no source gives a distance. It stands for flame contact, because
  flames flicker and lean. It must not be taught as a safe distance: radiant heat burns skin well before.
- **1 m is an electrical distance** (DIN VDE 0132 Table 8), not a heat limit. From roughly 80–105 kW upwards, 2.5 kW/m²
  reaches beyond 1 m; at 200 kW a person 1 m from the source gets about 5–6 kW/m², which hurts within about 15 s. The
  case is still acceptable because it is a small, incipient fire, fought for seconds with the wind at the back and
  the way out clear. If the heat hurts or the fire grows, step back and leave it to the fire brigade.
- **What the game may say:** "Too close: the heat can burn you. Step back." and, once the clothes burn, the advice
  in *Burning clothes and burns: first aid*. About the clothing: "Arc-rated clothing limits burning after a
  short flame or arc. It is not fireproof and does not let you stand in a fire." Do not say that it cannot burn,
  that it always goes out by itself, or that a fire blanket is the right choice.

Sources for this part: [NFPA handbook chapter](https://tsapps.nist.gov/publication/get_pdf.cfm?pub_id=900093),
[NFPA 502 report](https://docinfofiles.nfpa.org/files/AboutTheCodes/502/502_A2025_ROA_AAA_SD_RevisionReport.pdf),
[NOAA](https://response.restoration.noaa.gov/node/370), [Heus et al.](https://mdpi.com/2079-7737/11/8/1222),
[NUREG-2178](https://www.nrc.gov/docs/ML1611/ML16110A140.pdf),
[OSHA Appendix E](https://www.osha.gov/laws-regs/regulations/standardnumber/1910/1910.269AppE),
[EN ISO 14116 scope](https://knowledge.bsigroup.com/products/protective-clothing-protection-against-heat-and-flame-limited-flame-spread-materials-material-assemblies-and-clothing),
[DGUV-I 203-077](https://publikationen.dguv.de/widgets/pdf/download/article/786),
[FBFHB-006](https://publikationen.dguv.de/widgets/pdf/download/article/3703).

### Burning clothes and burns: first aid

What to do when clothes burn, and how to treat the burns afterwards. This holds at any workplace.

| Value / rule | Condition | Source | Confidence |
|---|---|---|---|
| Own clothes on fire: **stop, drop, cover the face with the hands, roll over and over** until the flames are out. Do not run | Alone, or until help arrives | Cheshire Fire & Rescue; no DGUV text found for the burning person | **Medium** |
| Someone else on fire: **use an extinguisher**. Stay **2–3 m** away, start at chest and shoulders, then work down; avoid the face | Workplace | DGUV FBFHB-006 (09/2026), section 3 | **High** |
| No extinguisher at hand for the other person: put the flames out with **water**, for example from an emergency shower. Stay away from live parts | Another person on fire | DRK Oldenburg ("Löschen Sie den Brand mit Wasser"); DGUV FBFHB-006, section 4, names a fixed emergency shower as a possible measure where the risk is higher | **Medium** |
| **Fire blankets are not suitable** for a burning person: they endanger the helper and press burning fabric onto the skin | Workplace | DGUV FBFHB-006, sections 3 and 5. The German Red Cross (DRK, Oldenburg) still advises a non-synthetic blanket or water | **High** (sources disagree; we follow DGUV, which is written for workplaces) |
| Afterwards: call **112** and get the burns treated. Take off burnt clothing that is **not** stuck to the skin; cover, keep warm | Burns | DGUV-I 203-001, 1.3 (section 8, "Burns"); NHS and British Red Cross agree on clothing that sticks | **High** |
| **Cooling, short:** only small burns (about palm size), briefly, against the pain; **never large areas** (hypothermia) | Burns | DRK Oldenburg (press release, 17 May 2017); DGUV-I 203-001, 1.3 | **Medium** (sources disagree) |
| **Cooling, long:** under cool running water for **20 minutes**, started as soon as possible. Do not put the whole body under a cold shower or in a cold bath (hypothermia) | Burns | NHS (20 minutes, within 3 hours); British Red Cross (at least 20 minutes, and the warning) | **Medium** (sources disagree) |

- **The sources disagree on cooling.** German workplace first aid cools only small burns; British advice cools for
  20 minutes. Both warn against cooling the whole body. The game therefore gives **no cooling advice**: it says to call
  112 and to get the burns treated.
- **What the game says:** "Do not run: stop, drop, cover your face and roll until the flames are out. Then call 112 and
  get the burns treated."

Sources for this part: [FBFHB-006](https://publikationen.dguv.de/widgets/pdf/download/article/3703),
[Cheshire Fire](https://www.cheshirefire.gov.uk/your-safety/in-the-event-of-a-fire/stop-drop-and-roll),
[DRK Oldenburg](https://www.lv-oldenburg.drk.de/mediathek/pressemeldungen/aktuelle-meldungen/meldung/drk-gesundheitstipp.html),
[NHS](https://www.nhs.uk/conditions/burns-and-scalds/treatment/),
[British Red Cross](https://www.redcross.org.uk/first-aid/learn-first-aid/burns).

### CO2 extinguisher reach and LV distance (E04)

Question (T-127): E04's extinguish step allowed `max_m` 2.75, i.e. 2.5 m from the body surface. Is that within the
reach of a portable CO2 extinguisher on a live 460 V panel?

| Value / rule | Condition | Source | Confidence |
|---|---|---|---|
| **Effective range** (*effektive Einsatzreichweite*) about **1–1.5 m** for **2 kg** (≥ 7 s discharge, 34B), about **1.5–2 m** for **5 kg** (≥ 13 s, 89B), working pressure about 58 bar | Portable CO2 extinguisher at +20 °C | DGUV Information 205-034 (10/2019) ch. 5, Table 3 *Ausgewählte technische Daten tragbarer CO2-Feuerlöscher* (primary text read) | **High** |
| Throw (*Spritzweite*) **5 m**, 13 s, 89B, "usable on electrical installations up to 1000 V (minimum distance 1 m)" | One 5 kg model (Jockel K 5 J), retailer page quoting the maker's data | <https://www.bueromarkt-ag.de/feuerloescher_jockel_k5j_5_kg,p-5650000.html>; other makers give 4–5 m in search snippets | **Medium** (single maker, via a retailer) |
| Minimum distance **1 m** with CO2 on live equipment **up to 1 kV** (HV ≤ 30 kV: 3 m, 2 m under supervision) | Fire fighting in electrical installations | DIN VDE 0132:2018-07 Table 8 (see § Fire or smoke in a 460 V LV panel) | **High** |
| EN 3 extinguishers suited to electrical installations are **marked** with the maximum voltage and the minimum distance, e.g. "bis 1000 V, Mindestabstand 1 m" | Marking, all EN 3 extinguishers | ASR A2.2 as quoted in DGUV-I 205-034 ch. 5 and ch. 10 (ASR A2.2 itself not read) | **High** (quote) |
| A 5 kg CO2 extinguisher needs ≥ **27.5 m²** free floor area in a closed room, a 2 kg one ≥ **11 m²** (5.5 m²/kg) | Indoor use, CO2 must stay below the harmful level | DGUV-I 205-034 ch. 6 | **High** |
| EN 3-7 sets fire ratings, minimum discharge durations and the dielectric test for water-based agents (clause 9); no throw or effective-range requirement was found | Extinguisher performance standard | DIN EN 3-7 (paywalled, not read) | **Low** |

**The sources disagree on "range".** Maker figures of 4–5 m are the **maximum throw** of the jet; the DGUV
figure of 1.5–2 m is the **effective** distance at which CO2 still puts a fire out (the gas disperses fast, and
DGUV-I 205-034 ch. 5 warns that it vanishes very quickly outdoors). For a rule that says "the fire goes out from
here", the effective range is the right value, and it is the more conservative one. We use it. Neither source says
whether the distance is measured from the horn or from the operator; we read it as from the operator, since the
horn is held at arm's length. **Medium** (interpretation)

**What it means for E04.** The game measures `min_m` / `max_m` from the **body centre** to the nearest face of the
target (`targetDistance` in `web/js/game.js`), so a body-surface distance needs **+0.25 m**.

- **Decision (user, 2026-12-22, after review): the kiosk has a 2 kg CO2 extinguisher.** The kiosk is a small room
  (leave it after discharge, see § Fire or smoke in a 460 V LV panel), and DGUV-I 205-034 ch. 6 allows a 5 kg CO2
  extinguisher in a closed room only with at least **27.5 m²** of free floor (2 kg: 11 m²). A 5 kg unit there would
  contradict our own small-room rule.
- Minimum: 1.0 m from the body surface (DIN VDE 0132 Table 8) → **`min_m` 1.25** (unchanged).
- Maximum: the upper end of the **2 kg** effective range, 1.5 m → **`max_m` 1.75** (was 2.75, which is 2.5 m from the
  body surface: beyond the effective range of both sizes).
- Window: **1.25–1.75 m** (body surface 1.0–1.5 m). The schema already has `min_m` on interact and use steps, and
  `max_m` must be greater than `min_m`, so no schema change is needed.
- C11 is outdoors, where the floor-area limit does not apply, and keeps a **5 kg** extinguisher: 1.25–2.25 m (body
  surface 1.0–2.0 m).
- The pool keeps one `co2_extinguisher` item (its description gives both ranges); each step names its size in its
  text (E04: 2 kg, C11: 5 kg), so no second tool item, icon or hand model is needed.

## Switching

Basis for operating disconnectors, switches and circuit breakers (cases C02, C04). Isolating a circuit for work
is rule 1 of the five safety rules (section 4, EN 50110-1 6.2.2); this section covers *how* the switching devices
are operated. EN 50110-1:2023 5.2 "Operating activities" covers switching in general (heading seen in the
preview, text not read).

### Device types and what they may break

| Device | What it may make/break | Source | Confidence |
|---|---|---|---|
| **Disconnector** (DE *Trennschalter, Trenner*) | Provides an isolating distance in the open position. It may open or close a circuit only when **negligible current** is broken or made, or when there is no significant change in voltage across its poles. It has **no load-breaking capability** and no arc-quenching chamber. | IEV 441-14-05 (IEC 60050-441), the vocabulary IEC 62271-102 uses (scope: AC disconnectors and earthing switches > 1 kV) | **High** (IEV wording via Electropedia search extract; IEC 62271-102:2018 preview: scope, TOC) |
| Disconnector, special ratings | Optional bus-transfer and bus-charging current switching capabilities exist (IEC 62271-102 5.108, 5.110, Annex B), mainly for Ur > 52 kV. They do **not** cover load current. | IEC 62271-102:2018 TOC (5.108, 5.110, 9.2.106) | **High** (headings); content not read |
| **Switch / load-break switch** (*Lastschalter*) | Makes, carries and breaks currents under normal circuit conditions (including specified overload); carries short-circuit current for a specified time; may make, but not break, short-circuit current. | IEV 441-14-10; IEC 62271-103 (switches 1–52 kV) | **Medium** (definition from memory, matched by vendor reproductions; standard paywalled) |
| **Switch-disconnector** (*Lasttrennschalter*) | A switch that, in the open position, also satisfies the isolating requirements of a disconnector: may switch load current. | IEV 441-14-12; IEC 62271-103 | **Medium** (vendor reproductions of the IEV text) |
| **Circuit breaker** (*Leistungsschalter*) | Makes, carries and breaks normal and short-circuit currents. The device that interrupts the load before a disconnector is moved. | IEC 62271-100 | **High** (definition well established) |
| LV disconnector | Off-load device; may not be used for functional switching (BS 7671 Table 537.4). IEC 60947-3 utilisation categories AC-20A/B = no-load making/breaking. | IET Wiring Matters (2026); IEC 60947-3 | **Medium** |

- Opening a disconnector under load draws an arc that it cannot quench: the arc can flash over sideways
  between phases into a three-phase arc fault (DGUV BGI 559, 3.1; IET Wiring Matters). **High**
- Earthing switches are not in this category: a non-fault-making earthing switch is closed only after the
  absence of voltage has been verified (BGI 559, 2 a). **High**

### Interlocks and switching sequence

| Rule | Condition | Source | Confidence |
|---|---|---|---|
| Interlocks between circuit breaker, disconnector and earthing switch; the interlock **must not allow the disconnector to open under load**; the breaker must be open first | HV installations (German retrofit guidance for older plant) | DGUV BGI 559 (1998) 3.2; 2 b) lists interlocking, fault-making earthing switches and non-interchangeable key locks as protection against switching errors (*Schaltfehlerschutz*) | **High** (full text read; old document, see note) |
| Some interlocks are mandatory in MV functional units (e.g. disconnector operable only with the associated breaker/switch open; no closing onto a closed earthing switch) | Metal-enclosed switchgear 1–52 kV | IEC 62271-200 (interlocking clause; 2011 edition 5.11 "Interlocking devices", 2021 clause not seen); Schneider Electrical Installation Guide | **Medium** (secondary; standard paywalled) |
| Personal protection by PPE or signs alone is **not** enough; a technical measure is always required: load-break switches instead of disconnectors, interlocking, operation from a safe distance, or protective barriers (solid doors, arc deflectors) | Operating HV installations (DIN VDE 0101:1989 4.4 "Protection during operation") | DGUV BGI 559, 2 | **High** (text read) |
| **De-energise:** open the circuit breaker (or load-break switch), check its position indicator shows OFF, **then** open the disconnector and check the isolating gap / indicator | Disconnector without load-breaking capability | Follows from IEV 441-14-05 and BGI 559 3.2 ("Vor dem Öffnen muss der Leistungsschalter ausgeschaltet sein") | **High** |
| **Energise (reverse):** close the disconnector first (off-load), then close the circuit breaker | Same | Same logic; utility practice | **High** (principle); no clause states the reverse order verbatim |
| Position indication on disconnectors must be reliable (kinematic chain tested) | IEC 62271-102 6.104.3, 7.105 | IEC 62271-102:2018 TOC | **High** (headings) |

- An interlock can be missing, defeated or faulty in older plant: the operator still checks the breaker
  indicator before touching the disconnector. **Medium** (practice)
- BGI 559 is a 1998 guide (DGUV publication 3341) about bringing older plant up to DIN VDE 0101:1989; it is old
  but the only primary German text found that states the breaker-before-disconnector rule outright.

### Operating posture and arc-flash exposure

| Value / rule | Condition | Source | Confidence |
|---|---|---|---|
| Operate with **doors closed** using the external lever; tests on real switchgear show doors protect a lot | LV switchgear (example: 400 V load-break switch of an older, not arc-tested board) | DGUV-I 203-077 (2020) Annex 5, example 5.7.1, Fig. A 5-19 (p. 77) | **High** (text read) |
| **Stand to the side**, out of the area where the door would open; in tests the door **hinges usually held and the opening formed at the latch side**, so stand towards the hinge side | Same; a strong arc pushes the door open and vents through the opening. The game (C04) carries this rule over to 24 kV switchgear as a precaution; the source shows it only for 400 V | DGUV-I 203-077 Annex 5, example 5.7.1, note | **High** |
| APC 1 was enough to open that 400 V switch with the door closed (door protection not counted in the calculation) | Example values only (36 kA, 10 ms); each installation needs its own assessment | DGUV-I 203-077 Table A 5-9 | **High** (for the example) |
| Operating a **closed, arc-tested** installation: injury "practically impossible"; closed enclosed installation in good condition: "conceivable but very unlikely"; operating an **open** installation: "unlikely"; switching unknown or unmaintained plant: "rare" (higher risk) | Likelihood categories in the risk matrix | DGUV FB ETEM FAQ "Risikobetrachtung" D2; DGUV-I 203-077 Tables A 4-2, A 4-3 | **High** |
| For IAC-tested switchgear (MV: arc test per DIN EN 62271-200; LV: EN 61439-2 supplement, criteria 1–5), personal protection can be assumed when operating a **closed** installation; untested gear is treated like an open one | Closed doors, covers in place | DGUV-I 203-077 A3.4.1, note (p. 38–39) | **High** |
| No arc PPE needed in LV circuits ≤ 400 V with upstream protection ≤ 63 A (long-sleeved work clothing), or MSR circuits ≤ 25 A | LV only | DGUV-I 203-077 chapter 1 | **High** |

- **Game choice (conservative):** wear the arc PPE in section 3 (APC 2 at 24 kV, APC 1 at LV panels) even for
  closed switchgear. A trainee can rarely confirm the IAC rating and condition; NFPA 70E also says closed doors
  in most cases do not remove the need for PPE where the equipment state readily changes (130.5(B),
  informational note). **Medium** (judgement)
- **NFPA 70E (2024) comparison:** operating a circuit breaker or switch is "no" arc-flash likelihood only under
  a *normal operating condition*: properly installed and maintained, rated for the fault current, used per the
  instructions, **doors closed and secured, covers in place**, no evidence of impending failure (110.2(B)
  Exception No. 1; Table 130.5(C)). Otherwise "yes". Operating an **outdoor disconnect switch**
  (hookstick or gang-operated from grade) at 1–15 kV is listed with likelihood "yes" in any condition, so arc
  PPE is needed. **Medium** (public-law copy of the 2024 edition; the table's column layout was garbled in the
  text extract)

### Remote and racked operation

- Operating from a **safe distance** is one of the accepted technical measures. Outdoors the distance to the
  device often already gives it (e.g. a pole-mounted disconnector operated by a rod from the ground, operating
  handle below the transformer platform); indoors only in special cases (BGI 559 2 c, 3.3). **High**
- Where the plant is remotely controlled, switching on site is done only under the operator's instructions; if
  the plant lacks protection during operation, local switching can be forbidden (BGI 559 2 c). **High**
- NFPA 70E lists remote opening and closing, remote racking and arc-resistant switchgear as proven ways to
  reduce arc-flash risk (Table 130.5(C), informational notes). Racking breakers in or out counts as "yes"
  likelihood unless arc-resistant gear with doors closed and secured is used. **Medium**
- Withdrawable (racked) breakers in IEC switchgear are "removable parts" (IEC 62271-200:2021 6.104, heading
  seen); racking is interlocked with the breaker position (breaker open before racking). **Medium**
- **Game:** C02 opens the outdoor disconnector from the ground operating mechanism, off-load, in arc PPE; never
  climb towards the blades. C04 switches with the door closed, standing to the hinge side, in arc PPE.

## Working at height and replacing parts (C02, C09)

Basis for letting the player climb the transformer and the switch/portal structures (bushings at about 2.3 m,
structures up to 5 m) to change parts. Two hazards add up here: the zone rules of section 1 (now in three
dimensions) and falling. In a real substation, climbing is never a way to *get closer to live parts*. It is
only allowed on equipment that has been made dead for the work.

### When climbing onto or near HV equipment is allowed

| Rule | Condition | Source | Confidence |
|---|---|---|---|
| Climb or work on a part only after the **five safety rules** for that part: disconnect, lock, verify dead, earth and short-circuit, cover adjacent live parts; then permission to start work | Any work on HV equipment that is not live working | EN 50110-1:2023 6.2.2–6.2.7 (headings read); DIN VDE 0105-100 6.2 | **High** |
| Earth and short-circuit **on all sides from which the part can be fed**. A transformer is fed from the HV **and** the LV side (back-feed from LV generation, a parallel transformer or a temporary generator) | Transformers, switch-fuse units, ring cables | EN 50110-1 6.2.2 / 6.2.5 (disconnect "all sources"); practice | **High** (principle); clause wording not read |
| Neighbouring parts that stay live: either cover/barrier them (insulating covers, barriers, enclosures) or keep the safe distance under supervision | Work in the vicinity zone | EN 50110-1:2023 6.4.2 "Protection by screen, barrier, enclosure or insulating covering", 6.4.3 "Protection by safe distance and supervision" (headings read); 6.2.6 | **High** (headings); text not read |
| Distances apply to the **whole body, raised hands, tools and materials**, and to their uncontrolled movement (slipping, falling, springing away); loads and ladders keep the distance even while swinging or being moved | Any work near live parts | DGUV V3 § 7 DA (Tables 3, 4 and text); EN 50110-1:2023 4.11.3 and A.2 "Working distances", A.4 "Ergonomic considerations" (headings) | **High** (DGUV text read) |
| Moving ladders or bulky objects, and raising or lowering tools and material, near live parts: **1.5 m** (> 1 to 30 kV), **0.5 m** (≤ 1 kV) for skilled/instructed persons | Neighbouring parts stay live | DGUV V3 § 7 DA Table 3 | **High** |
| No conductive object (tool, tape, harness hardware) closer to exposed live parts than the minimum approach distance; remove or make non-conductive conductive articles within reach | US comparison | OSHA 29 CFR 1910.269(l)(3)(iii), (l)(7) | **High** |

- **3D zone rule for the game.** The game measures from the body surface (radius 0.25 m) and from the raised
  hand at 2.25 m above the feet (section 1, zone parity). On a ladder or platform at standing height *h*, the
  hand reaches *h* + 2.25 m: with live parts at 3.0 m, the hand is level with them from *h* = 0.75 m. So once
  the player climbs, the **horizontal** distance to any part still live decides the outcome. A tool in the hand
  adds its length. **Medium** (derived from the game's own rule; the 2.25 m hand reach mirrors the IEC 61936-1
  H = N + 2 250 mm logic)
- **Real case.** WorkSafeBC (incident 2023189800005, Sept 2023): a utility worker climbed a ladder onto a
  transformer that the work plan said would be de-energised. It was not. After two steps the carabiner on his
  harness touched equipment near the 25 kV and 138 kV bushings, causing an arc flash and serious burns. The
  ladder's security door padlock had been left open. **High** (official summary read)

### Ladders, platforms and fall protection

| Value / rule | Condition | Source | Confidence |
|---|---|---|---|
| Fall hazard exists above **1.0 m** fall height; 0.2–1.0 m needs a risk assessment | Workplaces and walkways | ASR A2.1 4.1(3), 4.1(4) | **High** |
| Order of measures: guard rails (*Absturzsicherung*) → catch devices (nets, scaffolds) → **PPE against falls** only if neither is possible | Same | ASR A2.1 4.2; DGUV-R 112-198 (2019); DGUV FB PSA FAQ | **High** |
| Construction sites: protection above **1.0 m** at stairs, wall openings and walkways; above **2.0 m** at all other workplaces | Construction work (e.g. building work in a substation) | ASR A2.1 8.2(6), 8.2(7) | **High** |
| Ladder as workplace: **standing height ≤ 2 m** freely; **2–5 m** only for short work, **≤ 2 h per shift** (not split between days or people); stand with **both feet on a step or platform**; standing position **≤ 5 m**; above 5 m use other equipment (scaffold, MEWP) | Portable ladders | TRBS 2121-2 as quoted in DGUV-I 208-016 section 2 | **High** |
| Carry **≤ 10 kg** of tools/material on a ladder; **three points of contact** (two hands and a foot, or two feet and a hand) when climbing | Portable ladders | DGUV-I 208-016 5.2 | **High** |
| Leaning angle **65–75°** (rung ladders), 60–70° (step-rung leaning ladders); fix the ladder head against slipping; extend **≥ 1 m** above the step-off point if used to get onto a structure; top three rungs not stood on; never step across from a stepladder onto a structure | Leaning and stepladders | DGUV-I 208-016 5.3; TRBS 2121-2 (1 m) | **High** |
| Do not use the ladder where electrical risks exist; near active electrical parts use a **non-conductive (GRP) ladder** | Near live electrical parts | DGUV-I 208-016 5.2 and 3.1.3 (GRP reduces the risk of current through the body) | **High** |
| Portable metal or other conductive ladders **not** near exposed energized lines or equipment | US comparison | OSHA 1910.269(h)(3) | **High** |
| Fall protection above **1.2 m (4 ft)** for workers in elevated locations, and **always for trainees**; qualified climbers on poles/towers use fall protection unless infeasible | US comparison | OSHA 1910.269(g)(2)(iv)(C)(2), (C)(3) and Note | **High** |

**PPE against falls (DGUV-R 112-198, September 2019, full text read):**

| System | What it does | Standards | Confidence |
|---|---|---|---|
| Restraint (*Rückhaltesystem*) | Limits movement so the edge cannot be reached: no fall at all. Preferred where possible | Harness EN 361 or belt EN 358 + lanyard EN 354/358 | **High** |
| Work positioning (*Arbeitsplatzpositionierung*) | Worker leans into the system with feet on the structure; prevents a fall. Typical on masts and portal steelwork, always with a back-up fall arrest | EN 358 belt/lanyard | **High** (definition); back-up rule **Medium** (practice) |
| Fall arrest (*Auffangsystem*) | Catches a free fall, limits the force | Harness **EN 361** + lanyard with energy absorber **EN 355**, or retractable **EN 360**, or guided type EN 353-1/-2; anchors EN 795 | **High** |

- **Free clearance below the feet** is needed so a fall arrest stops before the ground or equipment: fall
  distance + absorber tear-out length + **1 m safety margin**; the exact value is in the manufacturer's
  instructions (DGUV-R 112-198 7.3). **High**. With a 2 m lanyard and absorber the total is typically
  around 5–6 m, so on a **5 m structure** a lanyard with absorber may not arrest in time: use restraint, a
  retractable (EN 360) anchored overhead, or a guided fall arrester on a fixed ladder. **Low** (typical
  manufacturer figures, not from a standard)
- A **rescue plan** is required before a fall arrest system is used (DGUV-R 112-199). Motionless hanging in a
  harness **must not last longer than about 20 minutes** (suspension trauma; DGUV-R 112-198 chapter 6 note,
  DGUV-I 204-011). **High**
- Harness hardware is metal: keep the lanyard and carabiners away from parts that are still live (see the
  WorkSafeBC case). Anchor only to earthed steelwork of the dead bay. **Medium** (practice)
- Helmet with **chin strap** at height (so it stays on in a fall); EN 397 or EN 12492, EN 50365 for LV work.
  **Medium** (practice; EN 397 does not mandate a chin strap)
- **Never climb the transformer tank, radiators, conservator or bushings**: porcelain breaks, the lid is
  oily and has no edge protection, and the bushings are live unless the transformer is isolated and earthed
  on both sides. Reach the top only from a GRP ladder, a mobile scaffold or a MEWP, or from access points or
  platforms the manufacturer provides, once the transformer is dead. **Medium** (practice and the WorkSafeBC
  case; OSHA treats a transformer top used as a work surface as a platform needing fall protection, 1997
  interpretation; no German clause found that says it in these words)

### Typical replaceable parts in a 24 kV distribution substation

| Part | Procedure (short) | Source | Confidence |
|---|---|---|---|
| **HV HRC fuse-link** in a switch-fuse combination (ring-main unit, transformer feeder) | Striker has tripped the switch. Earth the feeder with the switch-disconnector's earthing position (in many units this earths **both** fuse holders, upper and lower); open the fuse compartment; withdraw the fuse slide; fit the new link with the **striker towards the indicated side**; close and restore. Find and clear the fault cause first | ABB UniSwitch manual 5.5.2; Siemens 8DJH manual (fuse replacement); IEC 62271-105 (switch-fuse combinations); EN 50110-1:2023 7.4.1 "Replacement of fuses" (heading) | **High** (manuals read); EN text not read |
| Same: **replace all three** fuse-links even if only one or two operated, because the others may have been stressed (they melt partly in 2-/3-phase faults). Exception only if verified that the others saw no overcurrent | Three-phase HV fuses | IEC 60282-1 (as cited by ABB UniSwitch 5.5.2, Siemens NXPLUS C / 8DJH, SIBA: "IEC 282-1 / VDE 0670-4, 23.2"); Endeavour Energy TB 0250 | **Medium–High** (consistent manufacturer citations; IEC 60282-1 paywalled, clause not read) |
| Same, **open (outdoor) fuse bases** | Feeder disconnected and earthed; use the **insulating fuse handle/tongs** (*HH-Sicherungszange*) rated for the voltage; never pull a fuse to break load | Practice; OSHA 1910.269(l)(9) (tools or gloves rated for the voltage; stay clear of the exhaust path of expulsion fuses) | **Medium** |
| **Cracked bushing or porcelain post insulator** | Transformer/bay out of service, earthed on **HV and LV** sides; bushings on oil transformers need oil level lowered and a specialist (manufacturer or transformer workshop); not a trainee task. Check also for oil leaks, flashover traces | IEC 60137 (bushings), IEC 60076-1; practice | **Low–Medium** (standards cited by number, not read) |
| **Surge arrester** (metal-oxide) | Arrester after a failure (disconnector flag dropped, cracked housing) is replaced dead and earthed; the replacement must match continuous operating voltage Uc and rating; the earth lead is reconnected | IEC 60099-4 (MO arresters), IEC 60099-5 (selection and application) | **Low–Medium** (cited by number) |
| **Disconnector contacts** (cleaning, greasing, adjusting) | Disconnector isolated and earthed **on both sides**; the operating mechanism locked; maintenance per manufacturer (IEC 62271-102 leaves maintenance to the manufacturer's instructions) | IEC 62271-102 (position indication 6.104.3 heading); practice | **Low–Medium** |

**Who may do what:**

- Only **skilled persons** (*Elektrofachkraft*) or **instructed persons** under a skilled person's direction
  and supervision work on electrical installations (DGUV V3 § 3; EN 50110-1 3.2.5/3.2.6). Switching and
  earthing at 24 kV only by persons authorised by the installation operator. **High**
- A trainee (instructed person) may, under supervision, replace HV HRC fuse-links in an earthed switch-fuse unit
  following the manufacturer's instructions, and carry tools and ladders. Bushings, arresters and disconnector
  contacts are specialist or skilled-person work. **Low** (judgement; company rules decide)

**Tools and PPE for these tasks:** HV voltage detector IEC 61243-1 (or the panel's VDS, IEC 61243-5), proven
live-dead-live (section 7); portable earthing and short-circuiting set **IEC 61230** applied with an insulating
earthing stick, **connected to the earth point first and removed last** (EN 50110-1 6.2.5 practice; IEC 61230
Annex C covers use, not read; **Medium**); insulating fuse handle for open fuse bases; padlock and tag;
insulating covers; GRP ladder; harness EN 361 + lanyard EN 355 or retractable EN 360; helmet with chin strap;
arc PPE (section 3) for switching and earthing, since the arc hazard comes from operating the devices; class 0
gloves for handling; safety footwear.

### Common fatal mistakes

| Mistake | Why it kills | Source | Confidence |
|---|---|---|---|
| Climbing the **wrong bay** or wrong transformer | The isolated, earthed bay is next to an identical live one; label and earth visible from the work position are the check | EN 50110-1 6.2 (identify the work location; 4.5 "Work location" heading); DGUV-I 203-016 (mark the working area) | **High** (principle) |
| **Neighbouring bay live**, not covered | Hand, tool or lanyard enters DL of the live phase while the worker concentrates on the job | EN 50110-1 6.2.6, 6.4; WorkSafeBC 2023 case | **High** |
| **Back-feed** (LV side, ring, generator, PV) | Transformer or cable becomes live from the "other" side; earthing only the HV side leaves it live | EN 50110-1 6.2.2; section "Feeder protection trip" above | **High** (principle) |
| **Dropping or swinging tools/material** onto live parts | Uncontrolled movement bridges the distance; also endangers people below | DGUV V3 § 7 DA (text on uncontrolled movements); EN 50110-1 4.11.3 | **High** |
| **No fall protection**, metal ladder, overreaching from the ladder | A fall from 2–5 m is often fatal; a metal ladder or reaching sideways brings the body towards live parts | ASR A2.1 4.1, 4.2; DGUV-I 208-016 5.2; OSHA 1910.269(h)(3) | **High** |
| Pulling a **fuse under load** or with an unrated tool | Arc at the fuse; burns, arc flash | OSHA 1910.269(l)(9); IEV 441-14-05 logic (no load breaking) | **Medium** |

- **Game proposal:** climbing is allowed only on a structure whose case has completed its isolation and earthing
  steps (`deenergised_by`). Climbing a structure that is still live, or reaching across from a ladder towards a
  live neighbour, is judged with the normal zone rule in 3D (fail at DL 0.22 m, warn at 1.5 m, measured from the
  hand at standing height + 2.25 m). Standing above 1.0 m without the harness (or above 2 m from a ladder
  without three points of contact) can be a penalty, and a GRP ladder is required near HV.

## Weather and outdoor work

Basis for the weather of a run (T-432); the design is in [Weather](weather.md). The pool's `weather` holds the advice and the
questions taken from it (T-433); no distance or limit of this section is a game value. A case id in a heading means that
the section answers a weather question at that station.
"Read" means we read the text of the source itself, "excerpt" means only a search extract. The FLIR, OSHA (letter and
*Flash hazards*), DGUV-I 208-016 and Schneider pages were read through a tool that returns quotes and a summary of the
page, not its full text.

EN 50110-1 was read in the **2013** edition (public copy). The 2023 edition has the same clauses in its table of
contents (6.1.3 "Specific requirements according to weather conditions", B.3 "Atmospheric conditions …"), but its
text was not seen. DIN VDE 0105-100:2015-10 contains the same headings (6.1.3, B.3.1–B.3.6; text left out in the
BG ETEM comparison we read).

### General rule for bad weather (C02, C03, C05, C07, C08, C09, C12)

| Rule | Condition | Source | Confidence |
|---|---|---|---|
| Starting or continuing work **shall be restricted** in adverse conditions, "e.g. lightning, heavy rain, fog, high winds" | Any work on electrical installations | EN 50110-1:2013 6.1.3 (read) | **High** (2013); 2023 wording not seen |
| With **poor visibility** at the work location no work shall start; work in progress is suspended after the site has been made safe | Fog, heavy rain, snowfall, darkness | EN 50110-1:2013 6.1.3 (read) | **High** |
| If safe work is no longer possible (examples: storm, rain, thunderstorm, darkness), the person responsible for the installation has the work stopped at once; whoever does the work stops it when it is no longer safe and may not be told to go on | Written for live working | DGUV Regel 103-011 (2006), section on carrying out the work (read) | **High** |
| Leave the installation, the tools and the work location in a safe state. Before restarting: check that insulating parts are clean and intact, get the authorisation again, and **verify the absence of voltage again** unless the location is still earthed and short-circuited | After an interruption in which the crew left | EN 50110-1:2013 6.3.7 (live working), 6.1.1, 6.2.4.1 (read) | **High** |

- No source we read changes DL, DV or the protective distances of section 1 for rain, fog or snow. EN 50110-1 6.3.7
  says that weather reduces insulating properties and restricts the *work*, not that a larger distance makes it
  safe. **Do not invent wet-weather distances.** **Medium** (absence of evidence)

### Thunderstorm

| Rule | Condition | Source | Confidence |
|---|---|---|---|
| Lightning seen, thunder heard or a storm approaching: work on exposed conductors, **or on apparatus directly connected to them**, "shall cease immediately where necessary to prevent danger", and the person in control of the installation is told | Outdoor and connected installations, also when switched off | EN 50110-1:2013 6.1.3 (read); B.3.3 (informative) names bare conductors, overhead lines and the substation equipment connected to them | **High** |
| **Live working** is not started, or is suspended | Any voltage | EN 50110-1:2013 6.3.7; DGUV Regel 103-011 section 7 (both read) | **High** |
| **Every** outdoor activity in the endangered area stops at once and people go to a safe place in time | Outdoor workplaces | ASR A5.1 (August 2025) 8.3.2 (read) | **High** |
| Danger is **high** as soon as thunder can be heard, **very high** with less than 10 s between flash and thunder (under 3.4 km), low again **30 minutes after the last thunder** | Judging by eye and ear | ASR A5.1 Table 4 (read) | **High** |
| Do not restart merely because the rain has ended | After the storm | ASR A5.1 8.3.2 no. 4 (read) | **High** |
| Safe place: a building with a lightning protection system, or an all-metal closed vehicle or cab. **An open shelter or canopy is normally not safe**, even a metal one. Inside, keep off outer metal and cable entries | Waiting | ASR A5.1 3.7, 8.3.3 (read) | **High** |
| No safe place in reach: away from high ground and masts, metal tools laid aside, apart from each other, crouch with the feet together, do not lean on walls or fences | Last resort only | ASR A5.1 8.3.3 (read) | **High** |

- **Same rule elsewhere.** OSHA/NOAA fact sheet FS-3863: go to a fully enclosed building or, if there is none, a
  vehicle, and stay at least 30 minutes after the last thunder (read). VDE lightning protection committee: 30
  minutes (read). SSEN *Operational Safety Rules* 2022, 4.5.7: work on exposed conductors in outdoor substations
  ceases on the near approach of a lightning storm "where necessary to prevent Danger" (read). Endeavour Energy
  (Australia, 2024) 6.34.1: stop when flash and thunder are 30 s apart or less, until 30 minutes after the last
  thunder, in a building or vehicle (read); it allows an earlier restart by judgement. **High**
- US comparison: thunderstorms "in the vicinity", high winds, snow and ice storms make live-line barehand work too
  hazardous (OSHA 1910.269(q)(3)(vi) Note, read). **High**
- **Switching.** No text we read says "no switching in a thunderstorm" in those words. An outdoor switching device
  is apparatus connected to exposed conductors and its operator stands outdoors, so EN 50110-1 6.1.3 and ASR A5.1
  8.3.2 together mean: **do not start local switching outdoors; stop.** Switching by remote control from a control
  centre is not covered by these texts. **Medium** (our reading)
- **Earthing does not make it safe to stay.** A lightning surge travels along the line to the earth electrodes of a
  structure (Endeavour 6.34.1), and step voltage is named in ASR A5.1 8.1. **High** (sources), **Medium** (conclusion)
- Indoors, weather may be ignored only if no overvoltage can come in from the connected outdoor installation
  (EN 50110-1:2013 6.3.7, live working). **High**

### Heavy rain and snow: tools, ladders and visibility (C02, C03, C05, C07, C08, C09, C12)

| Rule | Condition | Source | Confidence |
|---|---|---|---|
| Live working is forbidden or suspended in **heavy rain** | Any voltage | EN 50110-1:2013 6.3.7 (read) | **High** |
| Precipitation (rain, snow, hail, drizzle, hoarfrost) is "significant" once it hinders visibility; then the work should be interrupted | Depends on voltage, installation, method | EN 50110-1:2013 B.3.1, informative (read) | **High** |
| Outdoor work stops at the highest level (flooding, no visibility through snowfall, widespread ice; severe-weather warning) unless measures reduce the danger. Below that: follow the weather, inform people, change wet clothing | Workplaces outdoors | ASR A5.1 Tables 1 and 2 (read) | **High** |
| **HV voltage detector:** obey the mark on the device: "only indoors", "not in precipitation" or "also usable in precipitation" | > 1 kV | DGUV-I 203-001 and 203-002 (read) | **High** |
| The standard has indoor, outdoor and "exclusively outdoor" types; leakage current when wet is tested for the outdoor types | IEC 61243-1:2021 | Preview: contents 7.1.3, foreword (read); requirements not seen | **High** (headings) |
| **Two-pole LV tester:** for dry and humid conditions, indoors and outdoors, "not intended to be used under rain conditions" | ≤ 1 kV | IEC 61243-3:2014, scope (preview, read) | **High** |
| **Insulating stick:** only if marked for precipitation. Example (up to 36 kV): usable in rain and fog as an earthing stick, at most 1 minute without a break on a live part; wipe off dew before use | Product example, not a general limit | DEHN manual for ISN … STK sticks, no. 1772 (read) | **High** (product) / **Medium** (general) |
| **Insulating plates placed with a stick: not in precipitation** | Covering adjacent live parts | Same manual, citing DIN VDE 0682-552 (standard not read) | **Medium** |
| **Ladder:** not in weather that adds a danger: strong or gusty wind, ice, slippery snow; not with snow or dirt on it | Portable ladders | DGUV-I 208-016 5.2 (read) | **High** |
| Rainwear or high-visibility clothing over arc-rated clothing must itself be arc-rated | US comparison | NFPA 70E:2024 130.7(C), "Outer Layers" (read) | **High** (US) |

- **Insulating gloves.** IEC 60903:2014 has "Precautions in use" (A.5, heading read only). A vendor page repeating the
  guidance says gloves that got wet must be thoroughly dried (excerpt). **Low.** Nothing usable was found on
  insulating mats in rain; IEC 60832-1 and IEC 60855-1 gave no wet-use rule in the parts we could see.
- **Fixed outdoor insulators and bushings keep insulating in rain and snow.** They are designed and tested for it,
  unlike loose tools and objects, which count as insulating only when dry or marked for use in precipitation:

| Fact | Source | Confidence |
|---|---|---|
| Outdoor switchgear must withstand its power-frequency test voltage for 1 minute **dry and also wet**, under artificial rain. At a rated voltage of 24 kV that is **50 kV** to earth and between phases | IEC 62271-1:2007 6.2.2, 6.2.6.1 and Table 1a (identical Indian edition, read); rain test in IEC 60060-1:2025 4.4 (contents read) | **High** (2007); 2017 edition not read |
| Rain, condensation and an ice coating of 1 to 20 mm belong to the normal service conditions of outdoor switchgear | IEC 62271-1:2007 2.1.2 e) and g) (read) | **High** (2007) |
| Outdoor post insulators, line insulators and bushings have a wet test of their own | IEC 60168 4.8, IEC 60383-1:2023 clause 13, IEC 60137:2017 8.2 (contents read, values not seen) | **High** (that it exists) |
| The leakage path over the sheds (creepage distance) is chosen for the pollution at the site | IEC TS 60815-1:2025, scope (preview read) | **High** |

- **Limits of that statement.** The wet test is made on **clean** insulators (IEC 62271-1:2007 6.2.3, read). It does not cover
  a cracked or broken insulator, or heavy pollution: normal service conditions end at pollution level II, medium
  (2.1.2 d), read), and a moistened dirt layer can flash over (see *Haze and fog*). Ice or wet snow that **bridges
  the sheds** with a conductive water film, mostly while melting, can lead to a flashover (Taheri, doctoral thesis, Université du Québec à
  Chicoutimi, 2013, abstract and 2.4.3 read); IEC TS 60815-1 leaves ice and snow out. **High**
- **It changes no safety distance.** The insulator keeps the voltage from the frame, not from a person: the bare
  terminal and conductor on it are as live as in dry weather, and an insulator is never a place to touch. DL and
  DV stay the same. **High**
- **Snow on the ground takes away height.** Someone standing on it is higher, and so is the raised hand. With the
  game's numbers (hand at 2.25 m, DL 0.22 m): the transformer terminals at 2.3 m are only 0.05 m above the hand, so
  directly below them it is inside the live working zone **without any snow**; 0.05 m of trodden snow already lifts it level with them.
  Under the stations' live parts at 3.0 m the gap is 0.75 m, so trodden snow deeper than **0.53 m** would bring the hand into the live
  working zone. **Medium** (our arithmetic). National deviations confirm the principle: Finland
  has fence height consider local snow, Norway counts at least 700 mm of snow for live parts above public areas
  (EN 61936-1:2010 preview, 7.2.6 and 7.7, read). The clause of the main text was not seen.
- **Falling ice.** Plausible below conductors and portals, but no occupational source for substations was found. A
  vendor text (excerpt) says that conductors rebound when ice drops off. **Low**
- **Extreme cold:** interrupt work when tools become hard to use (EN 50110-1:2013 B.3.6, read). **High**

### Haze and fog

| Rule | Condition | Source | Confidence |
|---|---|---|---|
| Fog is "thick" when the person in control cannot see the team **and the live parts** they work on or near; then work should be interrupted | Work on or near live parts | EN 50110-1:2013 B.3.2, informative (read); 6.1.3 for poor visibility | **High** |
| Avoid working alone, agree a reporting system, stop dangerous lone work if nobody can see you | Limited visibility from precipitation | ASR A5.1 6.3.2 (read) | **High** |
| After a salt storm, fog or drizzle can reduce or bridge the insulation | Coastal salt | EN 50110-1:2013 B.3.5 (read) | **High** |
| A dirt layer that fog, dew or drizzle moistens conducts, and the insulator can flash over; crackling is a sign to keep away and report | Dirty outdoor insulators | Course notes and papers (excerpts); IEC 60815-1 not read | **Medium** (mechanism) / **Low** (sign) |

- Dry haze with every live part and sign still in view calls for no rule in the sources. **Medium** (absence of evidence)
- Not confirmed: that heavy rain washes insulators clean and so makes a flashover less likely.

### Extreme heat and arc-rated clothing (C02, C04, C05, C07, C09)

| Rule | Condition | Source | Confidence |
|---|---|---|---|
| Assessment temperature = air temperature plus corrections: work +2 °C (medium) or +4 °C (heavy), protective clothing with PPE +3 to +4 °C, full sun +5 °C, humid air +3 °C, wind −2 or −3 °C | Air above 26 °C, outdoors | ASTA recommendation on heat (2025), as given in DGUV FBVW-506 (2026) Tables 3–7 (read; ASTA text itself not read) | **High** |
| Measures **should** be taken above 26 °C, **must** be taken from 30 °C; from **35 °C** the place is not suitable without measures as for hot work | Assessment temperature | Same, 1.1 | **High** |
| Order: shade and ventilation, then moving the work to cooler hours, lighter or slower work and extra cooling-down breaks, then drinking, sun protection and watching for symptoms | Same | Same, Table 1 | **High** |
| Arc-rated clothing covers the body as completely as possible: sleeves fastened at the wrists, shirt tucked in, closed at the neck | While the arc hazard exists | NFPA 70E:2024 130.7(C), "Coverage" (read); OSHA *Flash hazards* page: rolled-up sleeves and unbuttoned clothing are "worn incorrectly" | **High** (US) |
| Heat is a hazard of its own: the employer assesses it and acts **while still protecting against the electrical hazard**, e.g. with lighter flame-resistant fabric and work/rest cycles | Electrical work in heat | OSHA letter of 2010-05-18 (read) | **High** (US) |
| Heat builds up under the arc face shield and it can fog; closed hoods without ventilation collect CO2 after a short time | Arc PPE | DGUV-I 203-077 (2020), Annex 5 example and clothing chapter (read) | **High** |

- **Example:** 33 °C, medium work (+2), arc PPE (+3), full sun (+5) gives 43 °C, far above 35 °C. With
  the same corrections, any air temperature above 26 °C (where the scheme starts) already ends above 35 °C. **High**
  (arithmetic)
- **May PPE come off?** Not where the hazard exists. Finish or make safe, **leave the zone**, then open the clothing and
  cool down in the shade. No German text was found that says this in one sentence; it follows from the coverage rule
  and from the PPE being required for the task. **Medium**
- No source gives fixed minutes for breaks in arc-rated clothing. Do not quote any.

### Weather and thermography (C06, C12)

| Rule | Condition | Source | Confidence |
|---|---|---|---|
| **Heavy rain or snow: no reliable measurement.** They are opaque to infrared; the camera reads the drops or flakes. Useful results are still possible in light, dry snowfall or light drizzle | Outdoor scan | FLIR i5 manual 17.6.2 (read) | **High** (vendor) |
| Rain and snow also cool the parts | Same | Same | **High** (vendor) |
| Wind: the excess temperature at 5 m/s is about **half**, at 8 m/s about 1/2.5 of that at 1 m/s; correction factors 2.06 and 2.54, not used above 8 m/s | Outdoor scan | FLIR i5 manual 17.6.1 (read); Fluke: great care above 10 mph | **High** (vendor); empirical |
| Record air temperature, wind and sky; consider sun, wind and moisture | Report | ASTM E1934-99a (excerpt of an old edition) | **Medium** |
| Sun heats parts and causes reflections: scan at night, before sunrise or under cloud where possible, and compare phases in the same light | Outdoor scan | Sun: table under *Thermography of a loose bolted joint (C12)*; time of day from practice | **Medium** / **Low** (time of day) |

- **Example:** a joint 20 K above its neighbour in calm air would show about 10 K at 5 m/s, "probable" instead of
  "major" in the NETA table. A cool reading in wind or rain is not an all-clear. **Medium** (derived)
- Fog and haze: no limit found. Over a few metres the effect of dry haze is probably small. **Low**
- Rain or fog can itself make insulators crackle, so the noise is even less proof of a loose joint. **Low**
- An IR window with the door closed protects from rain, but the door is never opened in rain to see better.
  **Medium** (follows from section 5)

**The camera's picture in each kind of weather** (T-443, T-455). Game values built on the rows above; add them to the table
*Values for the camera's picture of the whole site*. Only the air temperature of normal weather (20 °C) is used by a
station's text; the others are for the colours and should not be written on the screen.

| Weather | Air (°C) | Load rise, outdoor bare parts | Load rise, transformer | Change of surfaces without load | Sky | View |
|---|---|---|---|---|---|---|
| Normal | 20 | x 1 | x 1 | ground +1 K | darkest colour | clear |
| Haze | 12 | x 1 | x 1 | 0 K | about 10 K below the air | nearly clear over a few metres; soften distant edges |
| Heavy rain | 12 | x 0.5 | x 0.8 | -1 K (wet, evaporation) | about 5 K below the air | **no usable picture outdoors**: a grey, even veil with streaks near the air temperature; large warm shapes at most as a shadow |
| After a thunderstorm | 18 | x 0.8 | x 0.9 | -2 K on wet surfaces and puddles | about 10 K below the air | clear; wet surfaces look even and cool (water has a high emissivity) |
| Extreme heat, sun | 35 | x 1, plus 5 K | x 1, plus 5 K | gravel +18 K, concrete +15 K, light painted metal +8 K, dark painted metal +15 K, sunny side only; shade +2 K | darkest colour | clear; reflections of the sun on shiny metal move with the player |
| Snow | -2 | x 0.7 | x 0.9 | snow surfaces at the air temperature, never above 0 °C; a warm tank melts its snow | about 5 K below the air | light, dry snow: usable, with cold flecks. Heavy snow: veil as in rain |
| Volcanic eruption, light dry ash | 15 | x 1 | x 1 | 0 K | about 10 K below the air | all values are estimates: as haze, a little softer in the distance; no figure found (see *Volcanic ash and thermography*) |

- **Sun.** Phoenix, summer afternoon, air 41.8 °C: concrete 57.4 °C, gravel 60.4 °C, powder-coated metal 47.7 °C in the
  sun; 41.3, 44.3 and 40.4 °C in the shade (Dzyuban et al., Tables 2 and 3, summary read). A grey enclosure gets
  about 8 K, a dark one 15 to 20 K (web article naming IEEE C37.24, standard not read). In sun the ground
  can be warmer than healthy live parts, so the hottest colour is not the most loaded part. **Medium** / **Low**
- **Rain and snow** "have high emissivity and are impervious to infrared radiation", and a wet surface cools by
  evaporation (Testo pocket guide, *Weather*, read), which agrees with the FLIR row above. **High** (vendor). The factors 0.5,
  0.8 and 0.7 are estimates. **Low**
- **Fog:** dense mist weakens the measurement (Testo, read). FLIR sees no advantage over the eye below about 300 m of
  visibility, a large one in lighter fog (summary read). **Medium**
- The air temperatures are **game values**, not from a source. **Low**

### Weather, rescue, fire and the transformer (C10, C11, E01, E02, E04)

- **Rescue:** extra care in wet places (DGUV-I 203-001, 1.3). An insulating object must be **dry**: a wet broom or
  blanket does not count. Switching off first matters even more in rain. **High** (rule), **Medium** (wet object)
- **Rescue or fire during a thunderstorm:** no source weighing the two dangers was found. The game should not show it.
- **Fire outdoors:** wind decides the side of the attack and CO2 blows away (see *Cabinet fire*). Rain is no reason to
  count on the fire going out or on the cabinet being dead. **Medium** (derived)
- **Transformer in heat:** design ambient is at most **+40 °C** (IEC 60076-1 as given by Schneider Electric FAQ
  FA133122, read). Hotter air leaves less reserve at the same load, so an oil alarm on a hot day is realistic; the
  alarm values stay those of the nameplate. **Medium**
- **Trip during a storm:** weather is a likely cause, but not a known one: no reclosing on a guess (see *Feeder
  protection trip*). **Medium** (derived)

### Volcanic ash: insulators, bushings and equipment (C02, C03, C05, C07, C08, C09, C12)

T-454. "Read" and "excerpt" as above. The review of Wardman et al. (2012), their flashover paper (IEEE, 2014), Magill et al.
(2013) and Blake et al. (2018) could not be opened: what stands here comes from the USGS and GNS pages and posters by the same
authors, an INMR article by Wardman and Gutman, and abstracts.

**The exception to "outdoor insulators keep insulating".** A **clean** outdoor insulator is built for rain and snow. Ash is
pollution: **dry ash does not conduct, damp ash does.** Dew, fog, drizzle or light rain on an ash-covered insulator starts a
leakage current, then crackling, and at worst a flashover. Heavy rain and strong wind clean the insulator again.

| Fact | Condition | Source | Confidence |
|---|---|---|---|
| Dry ash is an insulator: resistivity above **1.56 × 10⁷ Ωm**. Wet ash: under 100 Ωm in one series, 100 to 1000 Ωm for loose fresh ash | Ash from several volcanoes | USGS *Conductivity*; INMR (both read) | **High** (order of magnitude) |
| Dew, fog, drizzle or light rain wets the ash and starts the leakage current. Heavy rain washes it off, strong wind takes away dry ash that has not cemented. INMR gives examples: over 10 mm/h, over 40 km/h | Station and line insulators | GNS poster 2013, USGS poster 2020, INMR (read) | **High** (rule), **Medium** (figures) |
| Critical thickness of **wet** ash: **1 mm** over at least 40 % of the creepage distance (USGS); under 3 mm over more than 50 % (GNS); about 1 mm on top **and** bottom, up to 3 mm on top only without a severe loss (INMR, tests); "about 5 mm" as an older estimate (INMR) | Fully or mostly covered, damp | All read | **Medium**: they disagree. Use 1 mm, the most careful |
| Flashover strength when completely covered with wet ash: about **30 kV per metre of creepage distance** for ceramic, 35 kV/m for polymer | Estimate by the authors | USGS *Insulator Flashover* (read) | **Medium** |
| Fine ash (under 0.5 mm) sticks and cements more readily. Whether grain size changes the conductivity is disputed | | Posters, INMR (read) | **High** / **Low** |
| Real case: at most **3 mm** of fine, damp, acid ash 6 km from the crater shut down a substation about 15 minutes after the eruption: 29,000 households. It recovered when the ash dried, failed again **when rain began**, and recovered after more rain and washing by hand | Aso, Japan, 8 October 2016 | Nagai and Nakada 2022 (read) | **High** |
| Counter-example: more than 3 mm at several substations without a wide outage (coarser ash, dry weather, resilient insulators, cleaning). Still 54 leakage and 29 flashover incidents, **mostly in light rain**, largely over after heavy rain | Shinmoedake, Japan, 2011 | Same; preprint of 2026 citing Magill et al. (both read); abstract of Magill et al. | **High** |
| Distribution insulators: ash in the ribs, wetted by light rain, lowers the insulation resistance, raises the leakage current and causes **corona**. Strain insulators, fused cut-outs and surge arresters are affected, solid-core pin insulators hardly | Tests up to 7 kV with Sakurajima ash | Kawabata et al. 1994, abstract and conclusions (read, Japanese) | **High** |

- **At 24 kV.** No test on a 24 kV insulator was found; only photos of ash-covered 33 kV insulators (INMR). Estimate: 24 kV between phases is
  13.9 kV to earth. An insulator with 480 mm of creepage distance (20 mm per kV, the usual figure for medium pollution, **from memory**)
  would withstand about 0.48 m × 30 kV/m = 14.4 kV when covered with wet ash. So **nothing is left as a margin**: a flashover at
  normal voltage is plausible, not certain. **Low** (our arithmetic)
- **What this changes for people.** DL and DV stay the same: no source changes them for ash. The danger is a flashover with
  an arc, and an earth fault that raises the voltage of the frame and the ground. So keep away from ash-covered insulators once
  they are damp or crackle, and report it. **Medium** (derived)
- **Other equipment:**

| Part | Effect of ash | Source | Confidence |
|---|---|---|---|
| Transformer | Cooling air is hindered; radiator fins and bushings are cleaned by hand, then with high pressure, switched off. Water can clog fins further (written for generators and air conditioning) | USGS *Response Plan*; USGS HVAC poster (read) | **High** (cleaning) / **Medium** (less cooling) |
| Fans, filters | Filters clog within hours in light ash (0.1-0.5 mg/m³ PM10) and at least hourly in thick ash | HVAC poster (read) | **High** |
| Open panels, electronics | Blocks grilles and fans; **wet** ash can short-circuit bare terminals. Modern electronics are rarely damaged | USGS *Equipment* (read) | **High** |
| Disconnector contacts | Hard to clean, because ash sticks in the contact grease | USGS *Response Plan*, naming a utility in Ecuador (read) | **High** (report) |
| Surfaces, windows, moving parts | Ash is abrasive: volcanic glass has a Mohs hardness of 5 to 6, feldspar 6 to 6.5. Blow at most at **210 kPa (30 psi)**, do not rub | USGS *Density & Hardness*, *Response Plan* (read) | **High** |
| Closed switchgear, SF6 bay housings | Nothing specific found. Outdoor bushings behave like the insulators above | | **Low** |
| Gravel | Ash may lower its resistivity and with it the permitted step and touch voltages. USGS contradicts itself: "reported" after Mount St. Helens 1980, elsewhere "not observed, but theoretically possible". No replacement needed while the mix stays above 3,000 Ωm | USGS *Substations*, *Transmission*; both posters (read) | **Medium** (direction) / **Low** (size) |
| Structures, lines | Damage typically above **100 mm**; trees fall onto lines above 10 mm. Bulk density dry 500-1500, wet 1000-2000 kg/m³ | Posters, USGS (read) | **High**; no matter for a light fall (1 mm is about 1 kg/m²) |

### Volcanic ash: people, ladders and tools (C02, C03, C04, C05, C07, C08, C09)

| Rule | Condition | Source | Confidence |
|---|---|---|---|
| Well-fitting certified dust mask: **FFP2**, N95 or P2; change it when clogged; a beard spoils the fit | Ash in the air, or stirred up by work | IVHHN text at USGS; three USGS posters (read) | **High** |
| Fitted goggles without side vents, no contact lenses, long sleeves, sturdy shoes, gloves | Same | IVHHN briefing note and guide (read) | **High** |
| Ash irritates airways and eyes and can scratch the cornea; skin irritation is less common, mostly from acid ash. People with lung disease avoid it | Same | IVHHN guide (read) | **High** |
| Horizontal surfaces, **ladders** named, can become very slippery; thin layers are slippery **wet or dry** | Any ash fall | USGS *Response Plan*; IVHHN guide (read) | **High** |
| A ladder is not used with dirt on it | Portable ladders | DGUV-I 208-016 5.2 (read, see *Heavy rain and snow*) | **High** |
| Live-line tools are **wiped clean and inspected before use each day**; one that stays contaminated is taken out of service. Insulating equipment is cleaned of foreign substances as needed; gloves get an air test | US rule, any dirt | OSHA 1910.269(j)(2), 1910.137(c)(2) (read) | **High** (US) |

- **FFP2 or FFP3?** The volcanic sources say FFP2 or its equivalent. With much crystalline silica the employer's risk assessment
  may ask for FFP3; no German text on volcanic ash was found. **Medium**
- **A damp cloth** does not filter better: the newer IVHHN text says so, an older IVHHN guide says the opposite. Use the newer. **Medium**
- **Mask under the arc face shield.** A dust mask or goggles never replace the face shield. There is no arc test standard for dust
  masks. NFPA 70E 130.7(C)(12), Exception 2, permits PPE that is not arc-rated against a second hazard, such as airborne contaminants, if the
  risk assessment finds the arc protection adequate (quoted by e-Hazard, read; the standard itself not opened). No German or European rule was found. So: only what the
  employer has approved for this use. **Medium**
- **Detectors, sticks, covers, gloves with ash:** no test was found. Dry ash does not conduct, but it holds moisture, scratches
  and hides damage; a film of damp ash on a stick is a leakage path. So wipe, inspect, and keep them in the bag until needed. While ash falls
  they do not stay clean. **Medium** (derived)
- **Visibility:** the rule of EN 50110-1 6.1.3 applies as in fog: no work where the live parts and the team cannot be seen. **High**

### Volcanic ash: stopping, cleaning and starting again (C02, C03, C05, C07, C08, C09, C12)

| Rule | Condition | Source | Confidence |
|---|---|---|---|
| Work is restricted in adverse conditions. Ash is not in the list of examples (lightning, heavy rain, fog, high winds), but the list is open | All work on installations | EN 50110-1:2013 6.1.3 (read, see *General rule for bad weather*) | **High** (rule) / **Medium** (applied to ash) |
| "Be aware of increased electrocution hazard if ash covers the ground. **Isolate and earth energized equipment before entering site.**" | Power plants after an ash fall | USGS poster for power plants 2020 (read) | **High** (that it says so). **The strictest rule found**; for walking the marked route in a light, dry fall the maintainer decided otherwise on 2026-12-29 (docs/weather.md) |
| Cleaning **switched off**: all equipment dead and earthed; by hand, also under the sheds, then high pressure; dry everything before switching on | Substations | USGS *Response Plan*, adapted from IEEE 957-2005 (read; IEEE 957 not read) | **High** |
| Cleaning **live** is possible with a method of its own: compressed air up to 210 kPa, insulated sticks with brush or cloth, water jet | Trained crews | Same | **High** |
| In Germany, hosing down outdoor insulators counts as **live working**, and cleaning of 1 to 36 kV installations is named too | Trained crews with the employer's order | DGUV Regel 103-011 (2006), lists (read) | **High** |
| Wash from the bottom up, with deionised water if possible. Clean-up water on ash-covered insulators has itself caused a flashover | Ruapehu, New Zealand, 1996 | USGS *Removal from Insulators*, *Historical Examples* (read) | **High** |
| Remove ash early, while it is dry: once damp it cements. Cleaning has started at **1 mm**; wherever substations were cleaned, flashover was avoided | | USGS *Adherence*, *Substations* (read) | **High** |
| Wind stirs ash up again for days to weeks: keep inspecting | | INMR, posters (read) | **High** |

- **Who decides:** the person responsible for the installation stops the work; whoever does the work stops when it is no
  longer safe (see *General rule for bad weather*). The operator decides on cleaning live, or a planned outage. **High**
- **What waits while ash falls:** ladders, opening panels, work at open terminals, anything that needs clean insulating tools. Closed doors stay
  closed. **What waits for longer:** everything near ash-covered live insulators as soon as it gets damp. **Medium** (derived)
- **Before starting again** (derived from EN 50110-1 6.3.7 and the rows above): no more ash falling and good visibility; ground and ladder clean; insulators
  inspected and, if needed, cleaned and dry; tools wiped, inspected, detector tested; panels free of ash before opening;
  authorisation given again, and absence of voltage verified again unless the place is still earthed. **Medium**
- **Before switching on:** insulators and contacts clean and dry, fans and filters free, tools and earthing removed. **Medium** (derived)

### Volcanic ash and thermography (C06, C12)

- **In the air:** dust absorbs and scatters infrared and adds its own radiation (review of 2025, dust section read, industrial
  dust). No limit for ash was found. Over a few metres in a light fall the error is probably small. **Medium** (effect) / **Low** (size)
- **On the parts:** the camera reads the surface of the ash, not the metal. A thin mineral layer probably looks dull and even
  (high emissivity), so shiny parts show up better, and a thick one insulates. No measurement found. **Low**
- Compare the same point on the three phases, as always; unequal ash falsifies the comparison. **Low** (derived)
- **Noise:** damp ash causes corona and crackling (Kawabata), so in ash the noise is no proof of a loose joint. **High**
- **Window and lens:** ash scratches. Blow or brush it off, never rub. **Medium** (derived from its hardness)

### Volcanic ash: rescue, fire and alarms (C01, C10, C11, E01, E02, E03, E04)

- **Open cabinet:** ash that gets in is one more reason to stop and report at once. **Medium** (derived)
- **Rescue:** no source on ash. The order stays the same; the ground is slippery. Dry ash does not make a dry wooden object
  conduct, a damp one is unreliable as always. **Medium** (derived)
- **Fire:** fighting the fire stays the same. Smoke is dark, rises and comes from one place; ash falls everywhere. **Low** (judgement)
- **Transformer alarm:** ash on radiators, fans and filters is a plausible second reason beside the load. **Medium**
- **Earth fault trip:** an ash-covered insulator is a likely cause in damp weather, never a known one: no reclosing on a guess. **Medium** (derived)
- **SF6 alarm:** room ventilation still has the priority; it draws in ash, so filters are checked afterwards. **Low** (judgement)

### Volcanic ash: lightning in the ash column (C02, C03, C05, C07, C08, C09, C12)

- Lightning is common in ash columns, mostly near the vent. In the drifting plume it can strike far away: over **100 km** downwind at Calbuco, 2015
  (Van Eaton et al. 2020, read, citing a paper of 2016). Electrically it is like that of a thunderstorm (same source). **High**
- So the distance of the volcano says nothing about safety below the plume. The rule of *Thunderstorm* applies unchanged: lightning seen
  or thunder heard means stop. No special rule for ash was found. **Medium** (applied)

### Volcanic ash: what a light fall looks like

| Property | Value for the picture | Basis | Confidence |
|---|---|---|---|
| Sky | Hazy and "dusty", sometimes **pale yellow**, grey where it is denser; no blue | USGS *During ash fall* (read) | **High** |
| Light | Dimmed, soft or no shadows, the sun at most a pale disc. Complete darkness belongs to heavy falls | Same; details estimated | **Medium** |
| Particles | Under 2 mm, from talcum-like powder to grit; angular; they fall straight and do not melt or float like snowflakes | IVHHN, USGS (read); movement estimated | **High** / **Low** |
| Colour | Light grey to black. In the game: light grey with a slight warm tint, matt, lighter than the gravel (99 86 62) and darker than snow; measured on the screen 155 146 130 | IVHHN (read); choice | **High** (range) |
| Deposit | **Under 1 mm**: a grey film on flat surfaces, sheds and the tops of housings, little on upright ones. From about 1 mm road markings disappear, some earlier | USGS *Roads* (read) | **High** |
| Growth during a run | None visible. At 100 g/m² an hour, half an hour gives about 0.05 mm (at 1000 kg/m³) | Our arithmetic, rate assumed | **Low** |
| Visibility | About **1 km** in a light fall 140 km from Ruapehu, 1996; **30 to 50 m** in stirred-up fine ash 235 km from Cordón Caulle, 2011. A 20 m site stays in view in both | HVAC poster (read) | **High** (cases) |
| Volcano | With 1 km of visibility it is **hidden or only a shadow** while ash falls; a clear outline is artistic licence. The game shows the eruption through the haze, so that players see where the ash comes from (maintainer). No lava, no glow near the site | Derived; choice | **Medium** |
| Sound | Unusual quiet; perhaps a smell of sulphur | USGS (read) | **High** |
| Air temperature | Not special: ash is cool at a distance. Suggested 15 °C, load rise × 1, sky only about 10 K below the air | IVHHN (read, cool); values estimated | **Low** (values) |

## Values used in the game

- **24 kV:** fail at **0.22 m** (DL). Warn at **1.5 m** (conservative; EN 50110-1 DV 1.22 m). Visitors and
  non-electrical work keep **3.0 m**.
- **460 V / 240 V:** fail on **contact** with bare live parts. Warn at **0.5 m** (conservative; EN DV 0.3 m).
  Non-electrical work keeps **1.0 m**.
- **Heights:** live parts on the 5 m structures at **≥ 3.0 m** (the requirement is ≈ 2.5 m). Insulator bases
  **≥ 2.25 m**. Yard fence **2.0 m**.
- **Game choice, not a design example:** the central 24 kV transformer has no fence. The game treats the site as
  for skilled persons only, and the trainee's own distance-keeping is the only protection. Its bushing terminals
  at 2.3 m are a **deliberate hazard**, below the ≈ 2.5 m height for unprotected live parts (§ 2, EN 61936-1 7.2.4). A person
  directly behind the tank, with the raised hand (2.25 m) counted, is inside their live working zone (0.22 m) and is electrocuted
  **without touching anything**. The lesson: at 24 kV coming too close is enough, because the air breaks down before the
  hand arrives, and PPE does not change that. Further back and beside the tank is the vicinity zone (1.5 m), where the game
  warns and takes points without the 24 kV PPE. In front of the tank nobody is electrocuted; the warning zone ends 0.25 m
  from its front. The painted route and all stations are outside both zones. The way to the control
  kiosk in an emergency and back is not painted: walked straight, it passes beside the transformer through the warning zone (closest 0.34 m from a
  terminal, never the live working zone), so the trainee has to walk around the transformer. The
  whole fenced site is already the closed electrical operating area, so a real installation would need a
  protective barrier, an obstacle or an enclosure around the transformer, or its live parts raised to
  H ≥ 2.5 m (EN 61936-1 7.2.4).
- **PPE, LV panel:** arc-rated clothing APC 1 (APC 2 if specified), arc face shield, insulating gloves
  **Class 0**, EN 50365 helmet, safety footwear, IEC 60900 tools, two-pole detector IEC 61243-3.
- **PPE, 24 kV switching:** arc-rated clothing APC 2, arc face shield, helmet, safety footwear, insulating
  stick, HV detector IEC 61243-1 or the panel's voltage detecting system. Gloves: Class 0 for handling;
  **Class 3** only if live HV contact work were modelled (it is not: no contact allowed).
- **Procedures:** five safety rules in order; live-dead-live; CT secondaries shorted before a meter is
  removed; VT never shorted; IR camera through a window or with arc PPE; rescue: isolate first, call 112.
- **Loose joint (C12):** scan from **≥ 1.5 m** (24 kV, from the ground); ΔT vs similar phase **< 1 K** normal,
  **1–3 K** investigate, **> 3–15 K** warning, **> 15 K** (or > 90 °C) critical (NETA MTS Table 100.18); never tighten live: report,
  planned outage, five safety rules, torque wrench, re-scan under load.
- **Casualty on a live LV part (C10, 460 V AC):** the casualty cannot let go (let-go / immobilization from
  **5 mA AC**, IEC/TS 60479-1:2005 curve b; 460 V drives far more). Order: **do not touch → switch off at the
  main switch / main fuse → check consciousness → shout for help and have the AED fetched → check breathing →
  call 112 → CPR 30:2 with the AED if not breathing normally, otherwise recovery position and keep warm →
  hospital check in every case** (DGUV-I 203-001, 1.3–1.5; first-aid order as in the 1.3 algorithm graphic). Touching the casualty while the supply is on puts the rescuer in the circuit, so the
  game fails it as an electrocution. Pulling them free with a dry insulating object is a last resort, only if the
  supply cannot be switched off. The game must not reward it while the main switch is reachable. **Show:** a rigid,
  clenched casualty with at most a fine tremor, maybe one small flash at contact, and the panel hum. Flailing
  convulsions, continuous sparks and a buzz from the body are stylisation; keep them out or keep them minimal.
  After isolation the casualty collapses or is dazed. They still go to a doctor, and "sticking" is a reason for
  inpatient ECG monitoring.
- **Cabinet fire (C11):** outdoor LV cabinet, **240 V** suggested (460 V also valid; same distances). Order:
  **alarm** (112, warn others), **isolate upstream** from a safe place, **extinguish** an incipient fire with
  **CO2**, **watch for re-ignition**. Stand **≥ 1.0 m** from the cabinet (DIN VDE 0132 Table 8) and within the
  effective range, so **1.0–2.0 m** with a 5 kg extinguisher (1.0–1.5 m with 2 kg). Pool interact distances are
  measured to the body centre, so they add the 0.25 m body radius: C11 (5 kg) uses `min_m` **1.25** / `max_m`
  **2.25**, with the same offset as E04 (2 kg, 1.25–1.75). Keep the wind at your back,
  aim at the base and sweep, in bursts, keeping agent in reserve. **Wrong agents:** water or foam not marked to
  EN 3-7 clause 9 (fail); ABC powder is also not accepted, but that is a **game simplification**: the 460 V table
  above allows BC powder at 1 m with the operator's consent (DIN VDE 0132 Table 7). Too close (< 1 m) fails. Aiming at the
  flames or from out of range does not put the fire out. Leave if the fire grows or the extinguisher is empty.
  Treat the cabinet as live until the five safety rules are done.
- **Heat and burning clothes (C11):** `fire` in the pool, body surface to the visible flames, while the fire burns.
  C11 warns from `heat_m` **0.7 m** (the first entry is free, a later one costs points once per station), and clothes
  catch fire from `burn_m` **0.15 m**. Both are **game values**, not safe distances. In C11 `heat_m` must stay below
  0.78 m, the distance at the closest allowed extinguishing position.
- **Panel smoke (E04):** extinguish from **1.0–1.5 m** of the panel (body surface): DIN VDE 0132 Table 8
  minimum, 2 kg CO2 effective range (DGUV-I 205-034 Table 3; the kiosk is a small room, and 5 kg needs ≥ 27.5 m² of
  free floor, ch. 6). Pool window `min_m` **1.25** / `max_m` **1.75** (§ CO2 extinguisher reach and LV distance
  (E04)).

## References

- EN 50110-1:2023 *Operation of electrical installations – Part 1: General requirements*, iTeh preview
  (foreword, 3.x definitions, TOC 6.2):
  <https://standards.iteh.ai/catalog/standards/clc/1b0a0556-70ff-4d0f-a322-ca2d7d05af90/en-50110-1-2023>
- DIN VDE 0105-100:2015-10; Bayernwerk leaflet with Table 103:
  <https://www.haiming.de/fileadmin/user_upload/Anlage_Stellungnahme_Bayernwerk_Gefahrenzone_und_Schutzabstaende_bei_Arbeiten.pdf>
- DGUV Vorschrift 3, § 7 with Durchführungsanweisung (Tables 2–4):
  <https://vorschriften.bgn-branchenwissen.de/daten/dguv/3/7.htm>
- EN 61936-1:2010 (national deviations, preview):
  <https://cdn.standards.iteh.ai/samples/16838/611c813c19d94ee2b243aad32b27d81b/SIST-EN-61936-1-2011.pdf>;
  IEC 61936-1:2021 <https://webstore.iec.ch/en/publication/6119> (paywalled)
- Austrian Elektroschutzverordnung 2012, Annex 1/2: <https://www.jusline.at/gesetz/esv_2012/paragraf/anlage2.pdf>
- DGUV Information 203-016 *Kennzeichnung von Arbeitsbereichen … über 1 kV* (2016):
  <https://publikationen.dguv.de/widgets/pdf/download/article/518>
- DGUV Information 203-077 *Thermische Gefährdung durch Störlichtbögen* (2020), and DGUV FB ETEM FAQ:
  <https://dguv.de/fb-etem/sachgebiete/elektro_feinmechanik/themenfeld-el-anlagen/faqs/stoerlichtbogenschutz/index.jsp>
- IEC 60903:2014 *Live working – Electrical insulating gloves*: <https://webstore.iec.ch/publication/3871>; class
  table via Ansell: <https://www.ansell.com/us/en/hazards/electrical-resistance>
- IEC 61482-1-2, IEC 61482-2; EN 50365; EN 50321-1; EN ISO 20345; IEC 60900; IEC 60832; IEC 61243-1/-3/-5;
  IEC 61869-2; ISO 7010 (W012), cited by number and not read in full.
- NFPA 70E (2021/2024) thermography row, reproduced by Fluke:
  <https://www.fluke.com/en-ca/learn/blog/thermal-imaging/arc-flash-safety>; NFPA 70B (2023).
- DIN VDE 0132 (VDE 0132):2018-07 *Brandbekämpfung und technische Hilfeleistung im Bereich elektrischer
  Anlagen*, Tables 2–8 and clauses 4, 5, 7 (full text seen); summary: <https://forum-verlag.com/fachwissen/elektrosicherheit-und-elektrotechnik/din-vde-0132-abstaende-brandbekaempfung/>
- DGUV Information 213-013 *SF6-Anlagen und -Betriebsmittel* (2019):
  <https://publikationen.dguv.de/regelwerk/dguv-informationen/514/sf6-anlagen-und-betriebsmittel>
- Regulation (EU) 2024/573 (F-gases), Art. 10 and 13; Implementing Regulation (EU) 2025/627:
  <https://eur-lex.europa.eu/eli/reg_impl/2025/627/oj>; UBA on switchgear:
  <https://www.umweltbundesamt.de/en/topics/climate-energy/fluorinated-greenhouse-gases-fully-halogenated-cfcs/application-domains-emission-reduction/switchgear>
- IEC 60076-7:2018 limits as reproduced by Alliander:
  <https://alliander-opensource.github.io/transformer-thermal-model/theoretical_documentation/temperature_limits>;
  IEC 60076-2:2011 <https://webstore.iec.ch/en/publication/599> (paywalled)
- Schneider Electric FAQ FA269606 (oil transformer thermometer settings): <https://www.se.com/uk/en/faqs/FA269606>;
  FA327260 (Trihal, class F alarms), seen only as a search snippet
- VDE on resonant earthing in MV networks: <https://www.vde.com/erdschluss-reststrom>; L. Hofmann, *Sternpunkterdung*:
  <https://www.land-oberoesterreich.gv.at/Mediendateien/Formulare/Dokumente%20UWD%20Abt_US/4_RK_Sternpunkterdung_Hofmann.pdf>
- IEC 62271-1, IEC 62271-200, IEEE C37.2, EN 3-7, ASR A2.2, cited by number and not read in full.
- IEC 60050-441 (IEV) 441-14-05 *disconnector*, 441-14-10 *switch*, 441-14-12 *switch-disconnector*:
  <https://electropedia.org/iev/iev.nsf/IEVref_xref/en:441-14-05> (site blocks automated access; wording via
  search extract and vendor reproductions)
- IEC 62271-102:2018 *Alternating current disconnectors and earthing switches*, preview (scope, TOC):
  <https://assets.vde-verlag.de/iec-normen/preview-pdf/info_iec62271-102%7Bed2.0%7Db.pdf> (paywalled)
- IEC 62271-103:2021 *Switches for rated voltages above 1 kV up to and including 52 kV*; IEC 62271-100
  (circuit breakers); IEC 60947-3 (LV switches, disconnectors), cited by number and not read
- IEC 62271-200:2021 preview (TOC: 6.104 removable parts, 6.106 internal arc):
  <https://assets.vde-verlag.de/iec-normen/preview-pdf/info_iec62271-200%7Bed3.0%7Db.pdf> (paywalled); interlocks
  summarised by the Schneider Electric *Electrical Installation Guide*:
  <https://www.electrical-installation.org/enwiki/Interlocks_and_conditioned_operations>
- BGI 559 *Handlungsanleitung zur Anpassung von Hochspannungsanlagen – DIN VDE 0101 (05/89)* (1998), sections 2,
  3.1–3.4 (full text read): <https://publikationen.dguv.de/widgets/pdf/download/article/3341>
- DGUV Information 203-077 (09/2020), full text read for chapter 1, A3.4.1, Tables A 4-2/A 4-3 and Annex 5
  example 5.7: <https://publikationen.dguv.de/widgets/pdf/download/article/786>; DGUV FB ETEM FAQ
  "Risikobetrachtung" (D2):
  <https://dguv.de/fb-etem/sachgebiete/elektro_feinmechanik/themenfeld-el-anlagen/faqs/stoerlichtbogenschutz/risikobetrachtung.jsp>
- NFPA 70E (2024) 110.2(B) Exception No. 1, 130.5(B), Table 130.5(C), public-law copy:
  <https://law.resource.org/pub/us/cfr/ibr/inc/nfpa/nfpa.70e.2024.pdf>
- IET Wiring Matters, *Protective, isolation and switching devices explained* (July 2026):
  <https://electrical.theiet.org/wiring-matters/years/2026/110-july-2026/protective-isolation-and-switching-devices-explained-electrical-safety-guide/>
- EN 50110-1:2023 5.2 *Operating activities* (heading in the SIST sample TOC):
  <https://cdn.standards.iteh.ai/samples/70639/d56b2cf915854d53975e552586b1b839/SIST-EN-50110-1-2023.pdf>;
  the same sample gives the headings 4.5, 4.11.3, 6.4.2, 6.4.3, 7.4.1 *Replacement of fuses*, A.2, A.4 (text
  not included)
- ASR A2.1 *Schutz vor Absturz und herabfallenden Gegenständen*, 4.1, 4.2 and 8.2 (text read):
  <https://vorschriften.bgn-branchenwissen.de/daten/tr/asr_a2_1/4.htm>,
  <https://vorschriften.bgn-branchenwissen.de/daten/tr/asr_a2_1/8.htm> (edition date not shown on the page)
- DGUV Information 208-016 (ladders and steps), sections 2, 3.1.3, 5.2, 5.3 (quoting
  TRBS 2121-2): <https://vorschriften.bgn-branchenwissen.de/daten/dguv/208_016/inhalt.htm>. TRBS 2121-2 itself
  (BAuA site blocked automated access; read only as quoted there)
- DGUV Regel 112-198 *Benutzung von persönlichen Schutzausrüstungen gegen Absturz* (09/2019), full text read:
  <https://publikationen.dguv.de/widgets/pdf/download/article/1013>; DGUV Regel 112-199 (rescue) and
  DGUV-I 204-011 (suspension trauma) cited, not read; DGUV FB PSA FAQ:
  <https://dguv.de/fb-psa/fragen-und-antworten/faq-absturz/index.jsp>
- OSHA 29 CFR 1910.269 (g)(2)(iv)(C), (h)(3), (l)(3)(iii), (l)(7), (l)(9):
  <https://www.osha.gov/laws-regs/regulations/standardnumber/1910/1910.269>; OSHA interpretation 1997-12-18
  (transformer top as a platform), seen only as a search snippet:
  <https://www.osha.gov/laws-regs/standardinterpretations/1997-12-18-1>
- WorkSafeBC incident summary, *Worker seriously injured on transformer at electrical substation* (2023):
  <https://www.worksafebc.com/resources/health-safety/incident-investigation-report-summaries/worker-seriously-injured-on-transformer-at-electrical-substation>
- ABB UniSwitch manual 5.5.2 *Replacement of melted fuse links*:
  <https://www.manualslib.com/manual/1513333/Abb-Uniswitch.html?page=49>; Siemens 8DJH manual, fuse
  replacement: <https://www.manualslib.com/manual/1908523/Siemens-8djh.html?page=110>; SIBA HV fuse catalogue
  and Endeavour Energy TB 0250 (seen as search extracts)
- IEC 60282-1 (HV current-limiting fuses, paywalled), IEC 62271-105 (switch-fuse combinations), IEC 61230
  (portable earthing, preview TOC: <https://standards.iteh.ai/catalog/standards/iec/a6828b82-6df5-4e8a-92f2-9bef0ce1ff9e/iec-61230-2008>),
  IEC 60099-4/-5 (surge arresters), IEC 60137 (bushings), IEC 60076-1, EN 361, EN 354, EN 355, EN 358, EN 360,
  EN 795, EN 397, EN 12492, cited by number and not read
- ANSI/NETA MTS-2007 Table 100.18, as reproduced (courtesy NETA) in Fluke, *Electrical inspections using thermal
  imaging*: <https://media.fluke.com/e5fe5900-3285-4e45-8896-b10600678538_original%20file.pdf> (NETA MTS/ATS
  paywalled); study-guide summary incl. Infraspection Institute priorities:
  <https://open-exam-prep.com/study-guides/itc-ir-level-2/severity-classification/neta-ats-criteria>
- NFPA 70B (2023) 7.2.1, 7.4.1–7.4.6, 8.4, as reproduced by IRISS:
  <https://iriss.com/wp-content/uploads/2025/03/NFPA-70B-updated-4-24-24.pdf> (standard paywalled)
- FLIR i5 user manual, chapter 17 (17.3.5 classification of faults, 17.5.1–17.5.4 disturbance factors):
  <https://www.manualslib.com/manual/972353/Flir-Flir-I5.html?page=115>
- NASA KSC Reliability Preferred Practice, Technique AT-9 *Thermography*:
  <https://extapps.ksc.nasa.gov/Reliability/Documents/Preferred_Practices/at9.pdf>
- Fluke, *Helpful tips for inspecting electrical substations*:
  <https://www.fluke.com/en-us/learn/blog/thermal-imaging/electrical-substation-inspections>; Fluke CV401 IR
  window: <https://www.fluke.com/de-de/produkt/thermografie/infrarot-fenster/fluke-cv401>
- A. Messer, *Using Ultrasound and Infrared Technologies for Metal-Clad Switchgear Inspections*, IRinfo (2013):
  <https://irinfo.org/articles/07-01-2013-messer>
- IET EngX forum *Infrared Thermography* (emissivity of bare busbars):
  <https://engx.theiet.org/f/discussions/31991/infrared-thermography>
- Universität Hohenheim, *Agrartechnik* article (thermography fault groups I–IV):
  <https://440ejournals.uni-hohenheim.de/index.php/agrartechnik/article/view/2860/2592> (search extract only);
  TÜV SÜD *Understanding infrared findings* (search extract only, site blocks automated access)
- VdS 2858:2017-11 *Thermografie in elektrischen Anlagen*, VdS 2859, DIN 54191, IEC TS 62446-3:2017, IEC 60694 /
  IEC 62271-1:2017 Table 14 (temperature-rise limits; values via a reproduction of IEC 60694 Table 3 and the
  Schneider *Medium Voltage Equipment Design Guide*), cited by number and not read
- DGUV Vorschrift 3 § 6 and § 8 (text read): <https://vorschriften.bgn-branchenwissen.de/daten/dguv/3/6.htm>,
  <https://vorschriften.bgn-branchenwissen.de/daten/dguv/3/8.htm>
- DGUV Information 205-034 *Einsatz von Kohlendioxid (CO2)-Feuerlöschern in Räumen* (10/2019), chapters 2, 5, 7,
  10 and Table 3 (full text read): <https://publikationen.dguv.de/widgets/pdf/download/article/3573>
- Jockel K 5 J (5 kg CO2) data via a retailer page (throw 5 m, 13 s, 89B, up to 1000 V / 1 m):
  <https://www.bueromarkt-ag.de/feuerloescher_jockel_k5j_5_kg,p-5650000.html>
- DGUV Information 205-039 *Feuerlöscher richtig einsetzen* (folding card, 08/2021, full text read):
  <https://publikationen.dguv.de/widgets/pdf/download/article/4069>; same rules on the poster DGUV-I 205-025
  (05/2016): <https://publikationen.dguv.de/widgets/pdf/download/article/3110>
- OSHA eTool *Evacuation Plans and Procedures – Portable Extinguishers – Use* (PASS, re-ignition, CO2 horn):
  <https://www.osha.gov/etools/evacuation-plans-procedures/emergency-standards/portable-extinguishers/use>
- EN 50110-1:2013 (full text of 6.1.1, 6.1.3, 6.2.4.1, 6.3.7 and B.3 read in a public copy; replaced by the 2023 edition,
  whose table of contents keeps 6.1.3 and B.3):
  <https://aqtse.pt/wp-content/uploads/2020/11/Norma-Europeia-EN-50110-1_2013-2.pdf>
- BG ETEM, *DIN VDE 0105-100: Gegenüberstellung der Fassungen Oktober 2009 und Oktober 2015* (weather clauses as headings
  only): <https://medien.bgetem.de/medienportal/artikel/TTAzNA--/@@download/download>
- DGUV Regel 103-011 *Arbeiten unter Spannung* (01/2006; not checked for a newer edition):
  <https://medien.bgetem.de/medienportal/artikel/MTAzLTAxMQ--/@@download/download>
- ASR A5.1 *Arbeitsplätze in nicht allseits umschlossenen Arbeitsstätten und Arbeitsplätze im Freien* (08/2025), 3.7, 6 and
  8 read: <https://gewerbeaufsicht.baden-wuerttemberg.de/documents/20121/59845/5_A5_01.pdf>
- DGUV FBVW-506 *Hilfestellung zu den ASTA-Empfehlungen zu Hitze und Kälte* (06/2026):
  <https://publikationen.dguv.de/widgets/pdf/download/article/5255>
- OSHA/NOAA FS-3863 *Lightning Safety When Working Outdoors* (05/2016):
  <https://www.weather.gov/media/owlie/OSHA_FS-3863_Lightning_Safety_05-2016.pdf>; VDE, lightning protection outdoors:
  <https://www.vde.com/de/blitzschutz/ueber-uns/interessantes-aus-dem-abb/empfehlungen-bestaetigt>
- SSEN *Distribution Operational Safety Rules* 2022, 4.5.7 and 5.10.9:
  <https://ssen.co.uk/globalassets/safety/s1/pr-net-osm-006-ssen-distribution-operational-safety-rules---operational-safety-manual---section-1.1-rev1.00-public-branded.pdf>;
  Endeavour Energy *Electrical Safety Rules* (10/2024), 6.34.1:
  <https://edge.sitecorecloud.io/endeavouren152b-endeavouren7772-production9ea5-b88d/media/Endeavour-Energy/Publications/PDFs/Endeavour_Energy_Electrical-Safety-Rules_Oct-2024.pdf>
- OSHA 29 CFR 1910.269(q)(3)(vi) Note, 2020 print:
  <https://www.govinfo.gov/content/pkg/CFR-2020-title29-vol5/pdf/CFR-2020-title29-vol5-sec1910-269.pdf>; letter of
  2010-05-18 on heat stress and PPE: <https://www.osha.gov/laws-regs/standardinterpretations/2010-05-18>; *Flash hazards*:
  <https://www.osha.gov/electrical/flash-hazards>
- DGUV Information 203-001 (marks on voltage detectors): <https://publikationen.dguv.de/widgets/pdf/download/article/284>;
  DGUV Information 203-002 (2012): <https://publikationen.dguv.de/widgets/pdf/download/article/313>
- IEC 61243-1:2021, preview: <https://www.vde-verlag.de/iec-normen/preview-pdf/info_iec61243-1%7Bed3.0%7Db.pdf>;
  IEC 61243-3:2014, preview: <https://www.vde-verlag.de/iec-normen/preview-pdf/info_iec61243-3%7Bed3.0%7Db.pdf>;
  IEC 60903:2014, preview:
  <https://cdn.standards.iteh.ai/samples/19501/c8106d615d7d45728c25ba359f4377bc/IEC-60903-2014.pdf>
- DEHN, manual no. 1772 for insulating sticks ISN … STK:
  <https://media.voltimum.com/assets/catalogue/ch/dehn/3/0/3015590.pdf>
- FLIR i5 user manual 17.6.1 and 17.6.2 (wind, rain and snow):
  <https://www.manualslib.com/manual/972353/Flir-Flir-I5.html?page=123> and page 124
- Schneider Electric FAQ FA133122 (ambient temperature of transformers): <https://www.se.com/uk/en/faqs/FA133122>
- IS/IEC 62271-1:2007 (identical to IEC 62271-1:2007, replaced by the 2017 edition; 2.1.2, 6.2 and Tables 1a and 3 read):
  <https://law.resource.org/pub/in/bis/S05/is.iec.62271.1.2007.pdf>
- ABB, *Guidelines to the construction of a low-voltage assembly complying with the Standards IEC 61439 Part 1 and Part 2*,
  Table 7.1: <https://library.e.abb.com/public/851c5f31e1c142e89adc271788b45bbb/1SDC007110G0203.pdf>
- A. Abdali et al., thermal analysis of a 500 kVA distribution transformer, validated with fibre-optic sensors and
  thermography, *Int. J. Electrical Power and Energy Systems* 153 (2023) 109346:
  <https://vbn.aau.dk/ws/files/552064697/1-s2.0-S0142061523004039-main.pdf>
- Testo, *Pocket Guide Thermography* (sections 2.1, 2.2, *Measurements on glass*, *Measurements on metal*, 3.2):
  <https://static-int.testo.com/media/1d/b7/21fc65abbea1/Pocket-Guide-Thermography-EN.pdf>; FLIR manual with emissivity
  tables: <https://docs.rs-online.com/8512/A700000009060822.pdf>
- FLIR, *Can Thermal Imaging See Through Walls?*:
  <https://www.flir.com/discover/home-outdoor/can-thermal-imaging-see-through-walls/>, and *… Through Fog and Rain?*:
  <https://www.flir.com/discover/rd-science/can-thermal-imaging-see-through-fog-and-rain/> (summaries read)
- Fluke, *What causes a transformer to overheat?*:
  <https://www.fluke.com/en-us/learn/blog/thermal-imaging/transformer-infrared-inspection>; *Using thermal imaging cameras
  for electrical inspections*: <https://www.fluke.com/en-us/learn/blog/thermal-imaging/electrical-systems>; *How to
  diagnose high-voltage surge arresters* (extract):
  <https://fluke.com/en/learn/blog/power-quality/diagnose-high-voltage-surge-arresters>
- COMSOL conference paper on the temperature of a 2500 mm² XLPE cable: <https://ws-bos.comsol.com/paper/download/45531/Sun.pdf>
- B. McCaffrey, *Purely Buoyant Diffusion Flames*, NBSIR 79-1910:
  <https://nvlpubs.nist.gov/nistpubs/Legacy/IR/nbsir79-1910.pdf>; NUREG/CR-4527 Vol. 2 (extract):
  <https://www.nrc.gov/reading-rm/doc-collections/nuregs/contract/cr4527/vol2/>
- University of New South Wales, *Thermal radiation and how clothes work*:
  <https://animations.physics.unsw.edu.au/jw/thermal-radiation.htm>
- Dzyuban et al., surface temperatures at bus stops in Phoenix: <https://pmc.ncbi.nlm.nih.gov/articles/PMC8807448/>;
  sun on enclosures, web article naming IEEE C37.24:
  <https://industrialmonitordirect.com/blogs/knowledgebase/outdoor-switchgear-solar-temperature-rise-ieee-c3724-calculation>
- Wet tests and pollution, previews: IEC 60060-1:2025
  <https://www.vde-verlag.de/iec-normen/preview-pdf/info_iec60060-1%7Bed4.0%7Db.pdf>, IEC 60168
  <https://www.vde-verlag.de/iec-normen/preview-pdf/info_iec60168%7Bed4.2%7Db.pdf>, IEC 60383-1:2023
  <https://www.vde-verlag.de/iec-normen/preview-pdf/info_iec60383-1%7Bed5.0%7Db.pdf>, IEC 60137:2017
  <https://www.vde-verlag.de/iec-normen/preview-pdf/info_iec60137%7Bed7.0%7Db.pdf>, IEC TS 60815-1:2025
  <https://www.vde-verlag.de/iec-normen/preview-pdf/info_iects60815-1%7Bed2.0%7Den.pdf>
- S. Taheri, doctoral thesis on flashover of ice-covered station insulators (2013):
  <https://constellation.uqac.ca/2786/1/030620915.pdf>
- Excerpts only, for weather: ASTM E1934-99a, IEC 60903 use guidance on a vendor page
  (<https://www.powerandcables.com/iec60903-gloves/>), pollution flashover (course notes and papers), ice shedding
  (Hubbell). Cited, not read: DIN VDE 0682-552, IEC 60815-1, IEC 60832-1, IEC 60855-1
- Volcanic ash, USGS (<https://volcanoes.usgs.gov/volcanic_ash/>): pages `insulator_flashover.html`, `conductivity.html`, `adherence.html`,
  `ash_removal_from_insulators.html`, `response_plan_power.html`, `substations_switchyards.html`, `transmission_distribution.html`,
  `historical_examples_power.html`, `equipment_communications.html`, `density_hardness.html`, `roads_highways.html`, `during_ash_fall.html`,
  `protecting_against_ash.html` (IVHHN text on masks)
- Volcanic ash posters (2020), power transmission and distribution:
  <https://volcanoes.usgs.gov/vsc/file_mngr/file-251/Power-Transmission.pdf>; power plants:
  <https://volcanoes.usgs.gov/vsc/file_mngr/file-250/Power-Plant.pdf>; generators and HVAC:
  <https://volcanoes.usgs.gov/vsc/file_mngr/file-249/HVAC.pdf>; GNS Science, *Advice for Power Transmission and Distribution System Operators* (2013):
  <https://www.gns.cri.nz/assets/Our-Science/Subfiles/Natural-Hazards-and-Risks/Subfiles/Volcanoes/Ash-Impact-Posters/Advice_for_Power_Systems_Operators.pdf>
- J. Wardman, I. Gutman, *Effect of Volcanic Ash on Outdoor Insulators*, INMR: <https://www.inmr.com/?p=50506>
- M. Nagai, S. Nakada, impact of ash from the 2016 Aso eruption on the electric infrastructure, *J. Disaster Research* 17 (2022) 829-838:
  <https://www.jstage.jst.go.jp/article/jdr/17/5/17_829/_article/-char/en>
- Preprint on tephra and electricity in Japan (2026), sections on Shinmoedake and Aso:
  <https://egusphere.copernicus.org/preprints/2026/egusphere-2026-5468/egusphere-2026-5468.pdf>
- S. Kawabata et al., influence of Sakurajima ash on distribution lines, Kagoshima University (1994, Japanese):
  <https://ir.kagoshima-u.ac.jp/record/4627/files/AN00040363_v36_p65-71.pdf>
- IVHHN, *Health impacts of volcanic ash*: <https://www.ivhhn.org/information/health-impacts-volcanic-ash>; briefing note on clean-up (2021):
  <https://paho.org/sites/default/files/2021-04/IVHHN%20briefing%20note%20clean-up%20health%20and%20safety_FINAL.pdf>
- OSHA 29 CFR 1910.137: <https://www.osha.gov/laws-regs/regulations/standardnumber/1910/1910.137>; e-Hazard on respirators and arc flash (2020):
  <https://e-hazard.com/can-i-wear-an-n95-or-other-respirator-in-an-arc-flash-exposure>
- A. Van Eaton et al., lightning at Bogoslof, *Bull. Volcanology* 82 (2020) 24: <https://par.nsf.gov/servlets/purl/10171500>; review of interference in
  infrared thermography (2025): <https://arxiv.org/pdf/2502.17525>
- DGUV Regel 103-011 (2006), copy read for the lists of live work: <https://publikationen.dguv.de/widgets/pdf/download/article/999>
- Not opened, for volcanic ash (abstract or citation only): Wardman et al. 2012 (doi 10.1007/s00445-012-0664-3) and 2014 (doi
  10.1109/TDEI.2014.6832265), Magill et al. 2013 (doi 10.5047/eps.2013.05.010), Blake et al. 2018 (doi 10.1007/s11069-018-3205-3), IEEE 957, IEC TS 60815
