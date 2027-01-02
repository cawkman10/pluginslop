#!/bin/sh
# Fetches the libraries this is built with and applies the changes to Penumbra.GameData.
set -e
cd "$(dirname "$0")"
get() {
  git init -q "submodules/$1"
  git -C "submodules/$1" -c core.autocrlf=false fetch -q --depth 1 "https://github.com/$2" "$3"
  git -C "submodules/$1" -c core.autocrlf=false checkout -q FETCH_HEAD
}
get ECommonsLite Aether-Tools/ECommonsLite 65dee69c41f992dffd3ea6d04bb924579678a39f
get Luna Ottermandias/Luna 94d297172eaa4f3a26e51718cc9ba2beac01c13b
rm -rf submodules/Luna/ImSharp
get Luna/ImSharp Ottermandias/ImSharp 846669864a9aae87fa41052c64880001d5e90e1b
get Penumbra.Api Ottermandias/Penumbra.Api 5f4a6a19e11c7fdebdbf3cf1736d65259e21f656
get Penumbra.GameData Ottermandias/Penumbra.GameData 77fb64d04005d062a7e38227a267af178ce42072
get Penumbra.String Ottermandias/Penumbra.String e7f27e1d850f9afe17006caeef4a7b887378d55a
git -C submodules/Penumbra.GameData apply --ignore-whitespace "$(pwd)/penumbra-gamedata.patch"
