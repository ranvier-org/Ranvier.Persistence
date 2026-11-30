---
last_commit_released: 3cb9e0f97bbc1eb50d801bab23f0868b2eaec564
include:
  - ../../Directory.Build.props
updaters:
  - xml:
      file: Ranvier.Persistence.fsproj
      selector: /Project/PropertyGroup/Version
---

# Changelog

This changelog is generated from conventional commits by [EasyBuild.ShipIt](https://github.com/easybuild-org/EasyBuild.ShipIt).

## 0.2.0 - 2026-11-30

### ⚡ Performance Improvements

* *(persistence)* Guard PersistFrames decode length overflow, optimize positioned journal replay, and bump Ranvier to 0.2.7 (#17) ([3cb9e0f](https://github.com/ranvier-org/Ranvier.Persistence/commit/3cb9e0f97bbc1eb50d801bab23f0868b2eaec564))

<strong><small>[View changes on Github](https://github.com/ranvier-org/Ranvier.Persistence/compare/d1fd751ad062179d661b7cb3c4f1647307633716..3cb9e0f97bbc1eb50d801bab23f0868b2eaec564)</small></strong>

## 0.1.2 - 2026-11-23

### 🐞 Bug Fixes

* *(deps)* Align Ranvier core floors to 0.2.1 ([d1fd751](https://github.com/ranvier-org/Ranvier.Persistence/commit/d1fd751ad062179d661b7cb3c4f1647307633716))

<strong><small>[View changes on Github](https://github.com/ranvier-org/Ranvier.Persistence/compare/326cd231ca1907341207878b66c8f8052f674b9b..d1fd751ad062179d661b7cb3c4f1647307633716)</small></strong>

## 0.1.1 - 2026-11-14

### 🐞 Bug Fixes

* *(deps)* Build against Ranvier 0.2.0 (#3) ([326cd23](https://github.com/ranvier-org/Ranvier.Persistence/commit/326cd231ca1907341207878b66c8f8052f674b9b))

<strong><small>[View changes on Github](https://github.com/ranvier-org/Ranvier.Persistence/compare/058ddf2c9a83d69faf8f1a2965eb25676d1cb4fb..326cd231ca1907341207878b66c8f8052f674b9b)</small></strong>

## 0.1.1-preview.1 - 2026-10-28

### Fixes

- Activate trusted publishing from the independent ranvier-org/Ranvier.Persistence repository and update the repository metadata.

## 0.1.0-preview.1
