# Detection evaluation

How MediGuard's LASA detection was evaluated, what the results are and why the current settings were chosen. Reproduce every number here with:

```bash
dotnet run benchmarks/evaluate.cs
```

The scores are technical text-similarity signals used to order names for human review. They are not probabilities of a medication error and have not been clinically validated.

## Benchmark data

`benchmarks/naik-2009-lasa-pairs.csv` contains the 38 look-alike/sound-alike brand pairs from Table 1 of:

> Naik NA, Wal P, Kumari P, Wal A. *Look Alike and Sound Alike Names of Branded Medicines in Indian Pharmaceutical Market.* Journal of Pharmaceutical Research 2009; 8(3): 134–138. DOI 10.18579/jpcrkc/2009/8/3/79732 (CC BY-NC-ND 4.0).

The authors collected the pairs from CIMS, the Indian Pharmaceutical Guide and IDR, and from interviews with doctors and pharmacists at a tertiary-care hospital. The pairs were transcribed from the published table as printed, with these caveats:

- **Possible misspellings.** "Mircolac" may be a misprint of "Microlac", and "Perinorm" is listed with metronidazole. Both are kept as printed and flagged in the `Note` column.
- **Inferred word split.** For "Spasmonice / Spasmonil" the split between the two names was inferred from the extracted text.
- **Second source not used.** Paramathma (J Pharm Res 2015; 14(4): 98–101) reports 55 further pairs, but its PDF text could not be extracted, so they are not included.

**Labels.**
- **Positives:** the 38 published pairs.
- **Negatives:** all other pairs among the same 75 names, 2,737 in total.
- **Caveat:** a pair missing from the paper is not proof that it is safe to confuse. Some high-scoring "negatives" are plausibly real LASA pairs (Endocin/Indocid, Indocid/Inocin), so the precision figures below are lower bounds.
- **Size:** 38 positives is small, so differences of about 0.02 in a metric are within noise.

## Scoring alternatives

The table uses these columns:
- **AP:** average precision over the full ranking of all 2,775 pairs, independent of any cut-off.
- **F1:** the harmonic mean of precision and recall.
- **P and R:** precision and recall.

| Score | AP | Best F1 (cut-off) | P / R at 0.65 | P / R at 0.60 |
|---|---|---|---|---|
| **max(look-alike, sound-alike)** (chosen) | 0.817 | 0.795 (0.65) | 0.83 / 0.76 | 0.65 / 0.82 |
| look-alike only (mean of Levenshtein, Jaro-Winkler, bigram) | 0.785 | 0.789 (0.65) | 0.85 / 0.74 | 0.65 / 0.79 |
| sound-alike only | 0.815 | 0.784 (0.58) | 0.83 / 0.66 | 0.81 / 0.76 |
| Levenshtein only | 0.802 | 0.767 (0.58) | 0.81 / 0.58 | 0.80 / 0.74 |
| Jaro-Winkler only | 0.778 | 0.776 (0.84) | 0.19 / 0.89 | 0.10 / 1.00 |
| bigram Dice only | 0.629 | 0.677 (0.54) | 0.88 / 0.37 | 0.90 / 0.47 |
| mean of all four | 0.803 | 0.784 (0.62) | 0.82 / 0.71 | 0.64 / 0.79 |
| mean(Jaro-Winkler, sound-alike) | 0.829 | 0.822 (0.71) | 0.54 / 0.82 | 0.48 / 0.84 |

**Decision: keep max(look-alike, sound-alike).**
- **Close to the best:** its AP is within 0.012 of the best alternative, which is inside the noise of a 38-pair set.
- **The alternative may be overfitted:** mean(Jaro-Winkler, sound-alike) was chosen by looking at this same data.
- **Easier to explain:** a pair is flagged because it looks alike, sounds alike, or both, and the report says which.
- **Single metrics fall short:** Jaro-Winkler alone floods the review at these cut-offs, and bigram Dice alone misses most pairs.

## Cut-offs

Two cut-offs are set in `Detection` configuration.

**Catalogue review: 0.65** (was 0.70).
- This is the best-F1 point for the chosen score.
- At 0.70 recall was 0.71. At 0.65 it is 0.76, with 4 more flagged pairs across the benchmark's 2,775 pairs.

**Brand screening: 0.60** (was 0.70).
- A screening report lists at most 20 matches, so a lower cut-off adds recall (0.82) without flooding the reader.

**Why recall comes first.** In both workflows a missed confusable pair costs more than one extra pair for a pharmacist to dismiss. These are review-workload settings, not validated risk thresholds.

## Screening ranking

Each benchmark name was screened against the other 74 names plus the 91-name demo reference catalogue, which act as distractors. The table shows where the published partner ranked (76 queries, score cut-off disabled):

| Recall@1 | Recall@3 | Recall@5 | Recall@10 | Recall@20 | MRR |
|---|---|---|---|---|---|
| 0.750 | 0.855 | 0.895 | 0.961 | 1.000 | 0.819 |

## Candidate retrieval (blocking)

Catalogue review only compares pairs that share a first letter, a first sound, or two bigrams.
- **Pairs compared:** on the benchmark, 349 of the 2,775 pairs.
- **Published pairs skipped:** 2 (Amaryl/Reminyl and Vioxx/Zyvox), both scoring 0.43, far below either cut-off.
- **Regression test:** blocked and exhaustive comparison must give identical results at the 0.60 cut-off, so blocking costs no recall at any configured cut-off.

## Remaining false negatives

These published pairs score below the 0.65 review cut-off:

| Score | Pair | Why the text signals miss it |
|---|---|---|
| 0.63 | Perinorm / Pionorm | different middle letters, same ending |
| 0.62 | Micronac / Mircolac | transposition and substitution |
| 0.51 | Allegra / Viagra | same ending, different start |
| 0.50 | Lasix / Lenex, Zantac / Zyrtec | shape similarity in handwriting rather than spelling |
| 0.46 | Isordil / Plendil | shared "-dil" ending only |
| 0.43 | Amaryl / Reminyl, Vioxx / Zyvox | rhyme rather than spelling |
| 0.41 | Paxil / Plavix | handwritten shape |

These failures are mostly rhymes and handwriting-shape confusions, which character-edit measures do not capture. Catching them would need a suffix or rhyme signal and handwriting-shape features. Both are future work that should be evaluated on a larger, independently labelled set to avoid overfitting these 38 pairs.

## Sound-key rules

These rules were changed during the audit:
- **Single-letter words** are encoded as the letter's spoken name ("Telma H" → `TELMAECH`, "Pan D" → `PANDI`). Previously a final "H" was treated as silent, so "Telma" and "Telma-H" produced the same key and a sound-alike score of 1.00.

These rules were kept:
- PH→F, soft/hard C, CK→K, X→KS, Z→J, W→V
- aspirate H dropped after B/D/G/J/K/T
- EE→I, OO→U, Y as a vowel, silent non-initial H inside words, doubled letters collapsed

They are heuristics for Indian brand spellings and Indian English speech, not a validated pronunciation model.

## Strength and variants

Strength is not part of the score. Instead:
- **Strength and form variants of one brand are flagged** (Dolo 650 / Dolo 500, Glycomet / Glycomet GP). Picking the wrong strength or combination is a real error, and the explanation names the difference.
- **Exact duplicate listings are not flagged.** These have the same name, ingredients, form and strength, and are a catalogue data issue rather than a LASA pair.
- **Mass units are converted** before strengths are compared ("1 g" equals "1000 mg").

## Runtime

Measured on synthetic catalogues of pronounceable names on a 10-core machine. Pair finding runs in parallel.

| Medicines | Catalogue review | Screening one name |
|---|---|---|
| 1,000 | 0.2 s | 8 ms |
| 2,500 | 1.8 s | 19 ms |
| 5,000 | 5.7 s | 36 ms |

The synthetic names are built from 20 syllables, so they collide more than real brand names and this is close to a worst case. Catalogue reviews run as background jobs, so long reviews never hold a web request open.
