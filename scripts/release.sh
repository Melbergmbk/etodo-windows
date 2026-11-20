#!/bin/zsh
# Yeni Windows sürümünü yayınlar: CI'ın ürettiği kurulum dosyasını indirir, güncelleme listesini (appcast)
# bu Mac'teki anahtarla imzalar ve GitHub'da v<sürüm> yayını açar.
#   scripts/release.sh --dry-run   # her denetim + appcast üretimi, yükleme yok
#   scripts/release.sh             # gerçek yayın
# Önce main commit'lenip push'lanmış ve GitHub Actions "Windows" işi yeşil bitmiş olmalı.
# İmza anahtarı yalnız bu Mac'in Anahtar Zinciri'nde; hiçbir yere yüklenmez.
set -euo pipefail
cd "$(dirname "$0")/.."
repo=Melbergmbk/etodo-windows
dry=
[[ "${1:-}" == "--dry-run" ]] && dry=1

[[ -z "$(git status --porcelain)" ]] || { echo "Kaydedilmemiş değişiklik var; önce commit'le."; exit 1; }
[[ "$(git branch --show-current)" == main ]] || { echo "main dalında değilsin."; exit 1; }
git fetch -q origin main
[[ "$(git rev-parse HEAD)" == "$(git rev-parse origin/main)" ]] || { echo "main GitHub'daki ile aynı değil; önce push'la."; exit 1; }

# Uygulama kodu HEAD ile aynı olan en yeni başarılı CI çalışması (betik/README değişikliği uygulamayı değiştirmez).
run=
for line in ${(f)"$(gh run list --repo "$repo" --workflow Windows --branch main --status success --limit 30 --json databaseId,headSha --jq '.[] | "\(.databaseId) \(.headSha)"')"}; do
  id=${line%% *} sha=${line##* }
  if git cat-file -e "$sha^{commit}" 2>/dev/null && git diff --quiet "$sha" HEAD -- . ':!scripts' ':!README.md' ':!docs' ':!LICENSE'; then
    run=$id; break
  fi
done
[[ -n "$run" ]] || { echo "Bu koda ait başarılı bir CI çalışması yok; GitHub Actions'ı bekle."; exit 1; }
echo "CI çalışması: $run"

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
gh run download "$run" --repo "$repo" -n kurulum -D "$work/kurulum"
setup=$(ls "$work"/kurulum/Etodo-Setup-*.exe | head -1)
name=${setup:t}
version=${${name%.exe}#Etodo-Setup-}
tag=v$version
(cd "$work/kurulum" && shasum -a 256 -c "$name.sha256" >/dev/null) || { echo "SHA-256 tutmuyor: $name"; exit 1; }
gh release view "$tag" --repo "$repo" >/dev/null 2>&1 && { echo "$tag zaten yayınlanmış; yeni bir commit gönderip CI'ı bekle."; exit 1; }
echo "Kurulum: $name (sağlama tamam)"

# Anahtar yalnız bu sürecin ortamında; diske yazılmaz, ekrana basılmaz.
export SPARKLE_PUBLIC_KEY=$(sed -n 's/.*PublicKey = "\(.*\)".*/\1/p' src/Etodo.App/Updates/UpdateConfig.cs)
export SPARKLE_PRIVATE_KEY=$(security find-generic-password -s "Etodo Windows güncelleme anahtarı" -a etodo -w)
export DOTNET_ROOT=$HOME/.dotnet
gen=$HOME/.dotnet/tools/netsparkle-generate-appcast
base_url="https://github.com/$repo/releases/download/$tag/"

mkdir -p "$work/feed" "$work/bin"
cp "$setup" "$work/bin/"
"$gen" -b "$work/bin" -e exe -a "$work/feed" -u "$base_url" -n Etodo -o windows \
  --file-version "$version" --human-readable >/dev/null
appcast=$work/feed/appcast.xml
[[ -f "$appcast" && -f "$appcast.signature" ]] || { echo "appcast üretilemedi."; exit 1; }

# İmzaları uygulamanın gömülü açık anahtarıyla doğrula. Araç doğrulamada da iki anahtarı ister; sonuç son satırda.
check() { [[ "$("$gen" --verify "$1" --signature "$2" 2>&1 | tail -1)" == "Signature valid" ]]; }
check "$appcast" "$(cat "$appcast.signature")" || { echo "appcast imzası doğrulanamadı."; exit 1; }
setup_sig=$(sed -n 's/.*sparkle:signature="\([^"]*\)".*/\1/p' "$appcast" | head -1)
[[ -n "$setup_sig" ]] && check "$setup" "$setup_sig" || { echo "Kurulum dosyasının imzası doğrulanamadı."; exit 1; }
unset SPARKLE_PRIVATE_KEY
grep -q "${base_url}${name}" "$appcast" || { echo "appcast'teki indirme adresi beklenmedik."; exit 1; }
echo "İmzalar doğrulandı (sürüm $version)."

# README'deki sabit indirme bağlantısı için sürümsüz adlı bir kopya da yüklenir.
cp "$setup" "$work/Etodo-Setup.exe"
echo "Yüklenecekler: $name, Etodo-Setup.exe, appcast.xml, appcast.xml.signature → $tag"
if [[ -n "$dry" ]]; then
  echo "Deneme kipi: hiçbir şey yüklenmedi."
  exit 0
fi

# Etiketi GitHub kendisi oluşturur; gh başarısız olursa yerelde yarım etiket kalmaz.
gh release create "$tag" "$setup" "$work/Etodo-Setup.exe" "$appcast" "$appcast.signature" --repo "$repo" \
  --target "$(git rev-parse HEAD)" --title "Etodo for Windows $version" \
  --notes "Kurulum için: https://github.com/$repo#kurulum"
echo "Yayınlandı: https://github.com/$repo/releases/tag/$tag"
echo "İndirme bağlantısı: https://github.com/$repo/releases/latest/download/Etodo-Setup.exe"
