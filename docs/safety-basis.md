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
  terminals at 2.3 m are below H, a deliberate hazard (see the game choice under *Values used in the game*).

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
- Game: the camera works only through an IR window, or with arc PPE worn when the door is opened.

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

## 8. Rescuing a person in contact with a live part

- **Do not touch** the casualty while contact may persist. **LV:** disconnect (switch, fuse, plug, emergency
  stop). Only if that is impossible, separate the casualty with a dry non-conductive object while standing
  insulated. **High**
- **HV (24 kV):** do not approach. Keep away (step/touch voltage; arcs jump the DL gap). Have the network
  operator or control room switch off **and earth**. Only an electrically skilled person may declare the area
  safe. **Medium–High**
- Call **112** (EU emergency number). After isolation: check breathing, CPR and an AED if needed. Every victim
  of an electrical accident sees a doctor (risk of delayed arrhythmia). DGUV first-aid guidance. **High**
- Burning clothing: smother it, then cool burns.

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

### Feeder protection trip (earth fault)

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

### SF6 low-pressure alarm (24 kV gas-insulated switchgear)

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

### Fire or smoke in a 460 V LV panel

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

## Working at height and replacing parts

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

## Values used in the game

- **24 kV:** fail at **0.22 m** (DL). Warn at **1.5 m** (conservative; EN 50110-1 DV 1.22 m). Visitors and
  non-electrical work keep **3.0 m**.
- **460 V / 240 V:** fail on **contact** with bare live parts. Warn at **0.5 m** (conservative; EN DV 0.3 m).
  Non-electrical work keeps **1.0 m**.
- **Heights:** live parts on the 5 m structures at **≥ 3.0 m** (the requirement is ≈ 2.5 m). Insulator bases
  **≥ 2.25 m**. Yard fence **2.0 m**.
- **Game choice, not a design example:** the central 24 kV transformer has no fence. The game treats the site as
  for skilled persons only, and the trainee's own distance-keeping is the only protection. Its bushing terminals
  at 2.3 m are below the ≈ 2.5 m height for unprotected live parts (§ 2), so they are an open hazard. A raised
  hand (2.25 m) behind the tank reaches their live working zone (0.22 m), and that electrocutes the player. The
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
