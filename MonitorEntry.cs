static class MonitorEntry {
    static void Main(string[] args) {
        if(args.Length==1 && args[0]=="--warmup-monitor")Warmup.Monitor();
    }
}
