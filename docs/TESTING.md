# Testing & Validation Report

> Status: Outline placeholder (populated in Phases 9, 10, 15, and 16).
> Rule: Clearly separate **Unit**, **Simulated/Integration**, and **LiveGame** test results. Never claim an unrun game test passed.

## 1. Test Environment & Test Save Copy Setup

## 2. Automated Unit Tests (`Core.Tests` / `Native.Tests`)

## 3. Simulated / Integration Tests (`Integration.Tests`)

## 4. Live Game Benchmarks (1× to 100× & Instant)

## 5. Non-Interference Verification Checklist
- Player movement
- Attack speed & combat
- Mining
- Enemy AI & NPC behaviour
- Animations & UI animations
- Day/night cycles & weather
- General physics & global game time

## 6. Integrity & Recovery Verification
- Exact-once resource consumption & output generation
- Queues & simultaneous multi-station operation
- Save reload continuity
- Detach / Restore / Restart recovery

## 7. Native Hook Overhead Measurements
