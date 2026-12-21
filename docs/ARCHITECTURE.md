# Architecture

> Status: Outline placeholder (populated in Phases 2, 12, and 17).

## 1. High-Level System Overview

## 2. Backend Selection Matrix
- Official Mod API Backend
- Native YYC Runtime Backend
- Guided Memory-Discovery Backend

## 3. Managed vs Native Separation
- `src/Desktop/` (WPF / .NET 10 LTS / MVVM)
- `src/Core/` (Detection, Fingerprinting, Profiles, IPC, Config, Logging)
- `src/Native/` (Injector, GameHook, MinHook, RuntimeAnalysis, SignatureScanner, TimerHooks, GameMakerRuntime)

## 4. IPC Protocol & Threading Model (`FCA1` Named Pipes)

## 5. DLL Loading & Injection Strategy

## 6. Safety Boundaries & Unload Lifecycle
