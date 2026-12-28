// All suites in one exe, so the virus scanner has one new file to look at instead of four. Build with /main:AllTest, choose the suite with MEONG_SUITE.
static class AllTest {
  static int Main(string[] a) {
    Meong.L.En = System.Environment.GetEnvironmentVariable("MEONG_SUITE") == "LangTest"; // the other suites read the Indonesian texts
    System.Reflection.MethodInfo m = System.Reflection.Assembly.GetExecutingAssembly().GetType(System.Environment.GetEnvironmentVariable("MEONG_SUITE") ?? "LifeTest").GetMethod("Main", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
    return (int)m.Invoke(null, new object[] { a });
  }
}
