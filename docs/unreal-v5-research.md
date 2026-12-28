# Version 5 (Unreal): research

Status: research for T-312 (2026-12-28), input for the version 5 plan (T-285). It is not a plan: nothing is decided,
installed or built. All sources were checked on **2026-12-28**. The scope was decided afterwards: see the [desktop target](desktop-target.md).

Confidence: **high** = read in the official page, licence text or checked on the PC itself; **medium** = official but
only seen as a search excerpt, or a maintained project's README; **low** = a single third-party report or an estimate. Sections
marked *Inference* are our conclusions, not statements from a source.

## Recommendation

**Unreal is feasible, but not on the maintainer's current PC alone.** Start version 5 only once a Windows machine
is available on which the game can be built **and seen**: your own or a borrowed PC with a real graphics card, or a
rented cloud VM with one. A VM without a graphics card can only build.

| Question | Answer |
|---|---|
| Engine | **Unreal Engine 5.9** (10 December 2026), pinned; take 5.9.1 when it appears |
| Licence cost | No royalty for a free internal trainer. Whether a paid seat is needed **depends on who the licensee is** (our inference, see [section 1](#1-version-and-licence)): below $10 million group revenue a year, no; otherwise one seat per person. The seat price of about $1,850 a year comes only from a search excerpt, so check it |
| Rules | **A C++ twin in plain standard C++**, checked against `tests/parity`; it is tested in today's free CI without Unreal |
| Windows builds | **A Windows cloud VM started on demand** (with a graphics card if you also want to play there), or a Windows PC if you have one. Not GitHub's free runners (the engine does not fit the documented 14 GB), not this PC |
| This PC | Unreal editor: **no, not usable for real work**. Windows builds from Linux: **not supported by Epic's normal tools**; two experimental routes exist, neither suitable for a 5-day project |
| FAT drive | **Not for the engine, the project or its caches.** Only for storing finished builds and archives below 4 GB per file |
| 5-day scope | The version 2 slice: **C01, then E04**, on Windows desktop. Not the full `v2.0` subset |

If no Windows machine can be arranged, the sensible choice is to postpone version 5. Only the C++ rules could be
done without one, and they are of no use without the game.

## 1. Version and licence

All statements about the licence on this page are information, not legal advice.

### Verified

| Fact | Value | Source | Confidence |
|---|---|---|---|
| Current version | 5.9, released 2026-12-10. The fix for a known iOS web issue is announced for 5.9.1, no date given | [Release post](https://forums.unrealengine.com/t/unreal-engine-5-9-released/2880274), [release notes](https://dev.epicgames.com/documentation/en-us/unreal-engine/unreal-engine-5-9-release-notes) | high |
| Windows tools for 5.9 | Visual Studio 2026 recommended, 2022 17.14 minimum; Windows SDK 10.0.26100 | [Release notes](https://dev.epicgames.com/documentation/en-us/unreal-engine/unreal-engine-5-9-release-notes) | high |
| Unreal Engine 6 | Early Access targeted for the end of 2027. *Inference:* 5.9 is safe to start on | [State of Unreal 2026](https://www.unrealengine.com/news/state-of-unreal-2026-top-news-from-the-show) | medium (excerpt) |
| Licence text | EULA "Last updated: December 10, 2026", valid for 5.9 and later | [EULA in Epic's public repository](https://github.com/UnrealEngine/UnrealEngine/blob/release/LICENSE.txt) | high (read in full text) |
| Royalty, free product | None if the product does "not directly generate revenue" (Section 17(b)) | same | high |
| Royalty, internal use | None for distribution inside the corporate group for private use, or for use only at locations under your control (Section 17(c)) | same | high |
| Royalty otherwise | 5 % after the first $1,000,000 of a product's lifetime revenue (Sections 21, 22(b)) | same | high |
| Seats | Users developing a royalty-free product need a seat (Section 19(a)), **unless** you and your corporate group had less than $10,000,000 gross revenue in the last 12 months (Section 19(b)) | same | high |
| The $10 million limit is new | The 2024 limit was $1 million, so older pages still name that figure | [Indie Tooling](https://indietooling.com/posts/unreal-5-9-eula-source) | medium (secondary source; a search excerpt of Epic's change log agrees) |
| Non-commercial exception | Exists, but "all uses … by or on behalf of commercial entities are deemed to be for commercial purposes" (Section 19(b)) | same | high |
| Seat price | $1,850 per seat and year, **seen only in a search excerpt**, not on the page itself | [Licensing page](https://www.unrealengine.com/license) | medium (the site refused direct access) |
| AI agents | An agent needs no seat of its own, but the person it works for is a user (Section 19(a)), and an agent's download or use accepts the EULA for that person (preamble) | EULA | high |
| Giving the game to others | Players must get an end-user agreement that disclaims warranties and liability for the engine (Section 4) | EULA | high |
| Our own code | Stays ours; code is not Epic's "merely because it calls or links to" the engine (Sections 1, 2) | EULA | high |
| Another language | If you distribute an integration of a language other than C++, it must be free and in source code, including compiler and runtime (Section 4) | EULA | high |

### Inference

- **The seat question depends on who the licensee is.** If the trainer is made privately, the $10 million exception
  very likely applies. If it is made on behalf of a company whose group is above the limit, each person using Unreal
  needs a seat. This is our reading of Section 19; the company should confirm it.
- The release form (Section 20) does not seem to apply: it is for products that earn revenue and for engine tools.
- The repository can stay public with our own C++ in it. Engine files must never be committed: that would add
  conditions of the EULA to the repository.

## 2. The rules: C++ twin or the existing C# library

Facts behind the comparison:

| Fact | Source | Confidence |
|---|---|---|
| `rules/HvGame.Rules` has 4,397 lines of C#. Without the thermal views, task panel and two helper files, which the slice does not need, about 3,500 remain | counted in this repository | high |
| The fixtures are plain JSON: 23 traces, seeds, zones, view models and the flash schedule, already used by JavaScript and C# | `tests/parity` | high |
| UnrealSharp (C# plugin, MIT) lists Unreal 5.7–5.9, .NET 10.0.5 or newer, Windows "Supported", Linux "Experimental"; "packaged Linux builds have not been tested yet" | [README](https://github.com/UnrealSharp/UnrealSharp) | high |
| UnrealSharp is active (last commit 2026-12-28) but has no tagged releases, and its quick-start page still says 5.6–5.8 | [repository](https://github.com/UnrealSharp/UnrealSharp), [quick start](https://www.unrealsharp.com/getting-started/quickstart) | high |
| A C++ program can host the .NET runtime itself; the API supports only deployments that use an installed runtime | [Microsoft: custom host](https://learn.microsoft.com/en-us/dotnet/core/tutorials/netcore-hosting) | high |
| Native AOT turns C# into a native library without a runtime, but requires trimming | [Microsoft: Native AOT](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/) | high |
| Newtonsoft.Json, which our rules use, is listed among serializers incompatible with trimming | [Microsoft: trimming](https://learn.microsoft.com/en-us/dotnet/core/deploying/trimming/incompatibilities) | medium (excerpt) |

Comparison (*inference*; effort is relative, not measured):

| Option | Maturity | Effort | Main risk |
|---|---|---|---|
| **A. C++ twin** (recommended) | Unreal's native language | High once: port about 3,500 lines, then a trace runner | A fourth copy of the rules to keep in step. The fixtures detect differences |
| B. UnrealSharp plugin | Third party, no releases, tied to each engine version | Low for the rules, medium for set-up | The whole game depends on one community project; no proven packaged Linux build, which our free CI would need |
| C. Own .NET host in a small plugin | Microsoft's API is mature, our plugin would be new | Medium: a narrow interface that passes JSON | Every player PC needs .NET 10, or we must ship a runtime and prove that this works |
| D. C# compiled with Native AOT | Mature, but not with our JSON library | Medium to high: replace Newtonsoft.Json in a library that Unity and Godot also use | Changes working code of versions 2 and 3 |
| E. C# in a separate process | Simple technology | Medium: protocol, start, stop, crash handling | Two programs to install; a call for every frame; antivirus or company policy may block it |

**Why A:** the rules can be written as a plain C++ library with no Unreal types. Then the parity tests compile and run
on GitHub's free Linux and Windows runners in the same way as `dotnet test rules`, before any engine is available. The
game has no extra runtime to install. **Fallback: C**, if the port takes more than its share of the 5 days: it reuses
the tested library unchanged.

## 3. Where Windows builds can run

### Verified

| Fact | Value | Source | Confidence |
|---|---|---|---|
| Free GitHub runners | 14 GB documented SSD on `windows-latest` and `ubuntu-latest`; 4 cores and 16 GB RAM for public repositories | [Runner reference](https://docs.github.com/en/actions/reference/runners/github-hosted-runners) | high |
| Engine size, Windows | A 5.9 engine used in another project's CI: 41 GB zipped, 129 GB unpacked. It is a console set-up, so an ordinary install may be smaller | [sentry-unreal #1777](https://github.com/getsentry/sentry-unreal/pull/1777) | medium |
| Epic's container images | Linux development images only; no Windows development image | [unrealcontainers.com](https://unrealcontainers.com/docs/obtaining-images/official-images) | medium |
| Linux image on a free runner | 5.8 image: 24 GB compressed, 57 GB unpacked; about 92–95 GB free on a public-repository runner | [ue-actions](https://github.com/sniff-yt/unreal-relay) | low (one new project). [GameCI](https://game.ci/docs/cli/build/) reports only about 22 GB free, 52 GB after cleaning |
| Larger runners | Windows from 4 cores/150 GB to 96 cores/2,040 GB; 8 cores/300 GB costs $0.042 a minute ($2.52 an hour), also for public repositories | [Sizes](https://docs.github.com/en/actions/reference/runners/larger-runners), [prices](https://docs.github.com/en/billing/reference/actions-runner-pricing) | high |
| Who can use them | "Larger runners are only available for organizations and enterprises using the GitHub Team or GitHub Enterprise Cloud plans." This repository belongs to a personal account, so it cannot use them as it is | [Larger runners](https://docs.github.com/en/actions/concepts/runners/larger-runners) | high |
| Self-hosted runner | "should almost never be used for public repositories": a stranger's pull request could run code on it. This repository is public | [Secure use](https://docs.github.com/en/actions/reference/security/secure-use) | high |
| Cloud VM without a graphics card: builds only, the game cannot be played there | Azure D8as v5 (8 cores, no GPU), Windows, West Europe: $0.784 an hour | [Azure price API](https://prices.azure.com/api/retail/prices) | high |
| Cloud VM with a graphics card: builds and play tests | Azure NV12ads A10 v5, Windows, West Europe: $1.732 an hour | same | high |
| Disk for the VM | 512 GB standard SSD, West Europe: $38.40 a month, also while the VM is off | same | high |

### Options

| Location | Verdict (*inference*) |
|---|---|
| Free Windows runner | **No** for the game: the engine does not fit the documented 14 GB. **Yes** for the C++ rules tests, which need no engine |
| Free Linux runner with Epic's image | **Worth one trial** as an extra check that the code compiles and tests pass. It gives a Linux build, not a Windows one, and needs your GitHub account linked to Epic and a read-only package token as a secret |
| **Cloud VM, started by hand** | **Recommended.** Install the engine once, keep the disk, stop the VM after use. For 40 hours: about $69 with a graphics card (build and play), or $31 without (build only; play tests then need another machine), plus $38 a month for the disk; taxes and traffic come on top |
| Larger GitHub runner | Possible later. The repository would have to move to an organisation on a paid plan, with an engine image to avoid a download of about 40 GB per job |
| Self-hosted runner | Only with a private repository, or on a disposable VM that never runs outside pull requests |
| Your own Windows PC with a graphics card | The best option if one exists: no rent, and you can look at the result directly |

## 4. The maintainer's PC (Linux)

Checked on the PC on 2026-12-28 (confidence high); requirements from Epic's
[Linux page](https://dev.epicgames.com/documentation/en-us/unreal-engine/linux-development-requirements-for-unreal-engine) for 5.9
(high). The column "Result" is our *inference*.

| Part | This PC | Epic for 5.9 | Result |
|---|---|---|---|
| Graphics | older integrated graphics, no separate GPU | GeForce 2080 and 8 GB graphics memory recommended; Vulkan drivers named for AMD and NVIDIA only | **far below** |
| System | Ubuntu 20.04 | Ubuntu 22.04 recommended | above the stated minimum, not recommended |
| Processor | 4 cores | quad core, 2.5 GHz | meets the recommendation |
| Memory | about 32 GB | 32 GB recommended | practically meets it |
| Free disk | enough free SSD space | no figure given | enough for a Linux engine (low: no official size) |

### Is the editor usable there?

**No, not for real work.** Epic does not state that such graphics are blocked, so it may start, but it is far below the
recommended hardware. User reports of Unreal 5 on older Intel graphics under Linux describe start-up crashes and lost
graphics devices ([example](https://forums.unrealengine.com/t/ue5-crashes-on-startup-on-linux/529307)). Confidence:
high that it is outside the recommended hardware, medium that it is unusable; we did not install it to try.

*Inference:* the engine's command-line tools (compile, tests without graphics) could work on this PC, slowly. A
finished Unreal game would also run poorly here, so your play tests need another machine too.

### Can Windows builds be made from Linux?

**Not with Epic's normal tools.** Epic's Linux page says that "cross-compiling is only supported for Windows",
meaning from a Windows PC to Linux (high). Two other routes exist:

| Route | State | Why not now |
|---|---|---|
| Epic's [Wine containers](https://github.com/EpicGamesExt/WineResources) | Compiling and packaging for Windows under Linux: ["Supported for Win64, but still experimental"](https://github.com/EpicGamesExt/WineResources/blob/main/docs/status.md) (high) | Needs Docker 23 or newer, the engine source and a Windows build of the engine. Docker no longer lists [Ubuntu 20.04](https://docs.docker.com/engine/install/ubuntu/). Building the engine on 4 cores would be slow and may need more disk than is free (low) |
| Community patch [ue-linux-win64](https://github.com/Ezyrath/ue-linux-win64) | Says it was tested on 5.9.0; created October 2026, 4 stars (high) | Changes the engine source, needs a full engine build, Vulkan only, one author |

### What the FAT drive means

Verified: the drive is FAT32 on a hard disk, and programs cannot be started from it (high). FAT32 has a
[4 GiB limit per file, no links, no permissions and no case-sensitive names](https://learn.microsoft.com/en-us/windows/win32/fileio/filesystem-functionality-comparison) (high).

*Inference:*

- The engine's download archive is far larger than 4 GB, so it cannot even be stored there as one file.
- Programs cannot be started from it, so the engine cannot run from it.
- Projects and caches contain many small files and links; a FAT hard disk is slow and fragile for them.
- An Unreal checkout belongs on the SSD. The drive is fine for finished builds, screenshots and other archives
  below 4 GB per file.
- Reformatting it to ext4 would remove these limits but erases everything on it. This research does not suggest it.

## 5. Realistic scope for 5 days

**Recommended: the version 2 slice, C01 then E04**, first and third person, as a packaged Windows build. Five days
is the budget set by the maintainer; how the work splits within it is our estimate (confidence low, nothing measured).

| Day | Work | Needs the Windows machine |
|---|---|---|
| 1 | **Gate:** an empty 5.9 project packaged on the chosen Windows machine and started by you. In parallel, C++ seeds, zones and pool loading pass the fixtures | yes |
| 2 | The C++ rules the slice needs; a C01 and E04 trace, recorded from `game.js` first, passes in CI. Stretch goal: the full traces of release `v2.0` | no |
| 3 | Substation, C01 cabinet and kiosk from simple shapes and v1's CC0 assets; walking, camera, aiming | yes |
| 4 | Start screen, HUD, inventory, questions, SCADA view, report; electrocution with "Reduce flashing"; sound | yes |
| 5 | Packaged build, play test, fixes, documentation | yes |

**Stop rule:** if the day 1 gate fails, stop and decide again. Do not spend the other days on work-arounds.

Left out: the other 11 cases and 3 emergencies, task panel, Guide me, thermal cameras, ladders, VR, the assistant and
any web or Linux release. Lumen and Nanite, Unreal's advanced lighting and geometry, stay off: they need recent
graphics cards (Epic names RTX 2000, RX 6000 or Intel Arc for Lumen on its
[hardware page](https://dev.epicgames.com/documentation/en-us/unreal-engine/hardware-and-software-specifications-for-unreal-engine);
high), which training PCs may not have.

**Why not the `v2.0` subset** (6 cases, 2 emergencies, 7 station types), as in version 3? Version 3 could reuse the C#
rules and build in free CI from the first day. Version 5 has neither. The slice can also be compared directly with
version 2.

## 6. Decisions for the maintainer

1. **Who is the licensee, and does it, with its corporate group, earn $10 million a year or more?** If
   yes, budget one seat per person or do not use Unreal. Decide this first.
2. **Which Windows machine?** Own or borrowed PC with a graphics card, or a cloud VM with one (who pays, and which
   limit?). Without one: postpone version 5.
3. **Do you accept Epic's EULA?** You need an Epic account, and an agent's download counts as your acceptance.
   Agents should therefore download nothing from Unreal until you agree.
4. **Rules in C++ (A)**, with an own .NET host (C) as the fallback?
5. **Scope C01 then E04**, with the stop rule after day 1?
6. **What graphics hardware do the trainees' PCs have?** It sets the lowest quality level to build for.
7. **Does the repository stay public?** If yes, no self-hosted runner. A trial of the free Linux check needs your Epic
   link and a token.
8. **How is the build handed out?** Any download needs an end-user agreement and is too big for git.

## 7. Not verified

- **Nothing was installed or run.** Editor behaviour on this PC, build times and the size of a packaged game are
  unknown.
- **Epic's website refused automated access** (HTTP 403). The EULA was read in Epic's public GitHub repository
  instead; the seat price and the Unreal Engine 6 date come from search excerpts. Check the price before buying.
- **The size of an ordinary 5.9 installation** on Windows or Linux: Epic gives no figure. Plan 150–200 GB for engine,
  Visual Studio and project (estimate).
- **Whether Epic's 5.9 Linux image fits a free runner:** the two reports disagree. One CI trial would settle it.
- **The actual free space on `windows-latest`** may be above the documented 14 GB; we rely on the documented value.
- **How UnrealSharp ships .NET with a packaged game:** its quick-start page does not say.
