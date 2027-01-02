# Builds all suites into one exe and runs them strictly one after another, each with a hard limit. Stops at the first hang.
# Usage: bash tests/jalan.sh ["LifeTest pin" "UiTest" ...]   Without arguments: everything. The uji folder must be an Avast exception.
H="$(cd "$(dirname "$0")/.." && pwd)"; U="$H/uji"; W="$(cygpath -w "$U")"; export MSYS2_ARG_CONV_EXCL='*'
mkdir -p "$U"; R="$(cygpath -w "$H")"; CSC="$(cygpath "$WINDIR")/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
"$CSC" /nologo /target:exe /platform:x64 /codepage:65001 "/out:$W\\AllTest.exe" /main:AllTest "/win32manifest:$R\\app.manifest" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "$R\\src\\*.cs" "$R\\tests\\All.cs" "$R\\tests\\LifeTest.cs" "$R\\tests\\UiTest.cs" "$R\\tests\\LookTest.cs" "$R\\tests\\StatusTest.cs" "$R\\tests\\LangTest.cs" "$R\\tests\\SetupTest.cs" "$R\\tests\\SaverTest.cs" "$R\\tests\\PicTest.cs" "$R\\tests\\QuotaTest.cs" "$R\\tests\\DoodleTest.cs" "$R\\tests\\UpdateTest.cs" "$R\\tests\\AutoTest.cs" | grep "error"
[ "${PIPESTATUS[0]}" = 0 ] || exit 1; cp "$H/app/Meong.exe.config" "$U/AllTest.exe.config"
[ $# = 0 ] && set -- "PicTest all" "PicTest ai" "SaverTest all" "AutoTest all" "QuotaTest all" "DoodleTest doodle" "UpdateTest all" "LangTest all" "SetupTest all" "LifeTest memory" "LifeTest pin" "LifeTest size" "LifeTest window" "LifeTest strip" "LifeTest strip5" "LifeTest divider" "LifeTest play" "LifeTest toys" "LifeTest pals" "LifeTest family" "LifeTest card" "LifeTest type" "LifeTest restart" "LifeTest ai" "StatusTest set" "StatusTest look" "LookTest" "UiTest"
for j in "$@"; do set -- $j; n="${1}${2:+-$2}"; rm -rf "$U/hasil/$n"; mkdir -p "$U/hasil/$n/out" "$U/hasil/$n/cfg" "$U/hasil/$n/work"
  case $1 in UiTest) a="$W\\hasil\\$n\\work"; lim=560;; LookTest) a=""; lim=150;; *) a="$2"; lim=115;; esac
  s=$SECONDS; MEONG_SUITE=$1 MEONG_DIR="$W\\hasil\\$n\\cfg" timeout -k 5 $lim "$U/AllTest.exe" "$W\\hasil\\$n\\out" ${a:+"$a"} > "$U/hasil/$n/result.txt" 2>&1; c=$?
  echo "== $n exit $c $((SECONDS-s))s, PASS: $(grep -c ^PASS "$U/hasil/$n/result.txt")"; grep -v ^PASS "$U/hasil/$n/result.txt" | cut -c1-600
  if [ $c = 124 ] || [ $c = 137 ]; then echo "HANG, stopping"; exit 1; fi
done
