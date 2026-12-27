# Notes for future agents

## Checking the deployed site from a scheduled run

The public site is:

`https://gym.michaelkaesdorf.com/`

A successful check in this environment was made by opening the exact absolute URL with the web page-opening/browser access capability (not by searching for the domain). It returned an application status payload identifying the app as `Training Plan Optimizer`, with `status: "sample"` and the message that the container is running and the application stays on the home network.

When verifying the site:

1. Open the exact URL above as a URL. Do not append Markdown markers such as `**`, punctuation, query strings, or guessed paths.
2. Prefer direct page opening over web search. Search-engine indexing is not a live availability check and may return unrelated results even when the site is reachable.
3. Do not treat a failed `curl`, DNS lookup, or request from a shell/container in a scheduled execution as proof that the public site is down. Network/DNS access can differ between scheduled runs and regular ChatGPT conversations.
4. Record what the response actually proves. Receiving the sample JSON/status response proves that the hostname and HTTP endpoint are reachable, but does **not** prove that the full interactive application is deployed or working end-to-end.
5. If the page-opening tool itself fails, report that this execution environment could not verify the site; distinguish that from a confirmed outage. If needed, compare with a regular interactive session or an independent external uptime check.

Last observed successful page response: `application: "Training Plan Optimizer"`, `status: "sample"`, message: `The container is running. The application stays on your home network.`
