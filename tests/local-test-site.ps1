# Tiny static site for demonstrating the crawler end-to-end without the public internet
# (this environment is behind a content filter). Serves a handful of interlinked HTML pages
# on http://localhost:8099/ via HttpListener. Stop it with Ctrl+C or by killing the process.
$prefix = 'http://localhost:8211/'

$pages = @{
    '/'       = '<html><body><h1>Home</h1>
                   <a href="/page-a">A</a> <a href="/page-b">B</a> <a href="/page-c">C</a>
                   <a href="https://www.iana.org/">external</a></body></html>'
    '/page-a' = '<html><body><h1>A</h1><a href="/page-b">B</a> <a href="/">home</a></body></html>'
    '/page-b' = '<html><body><h1>B</h1><a href="/page-c">C</a></body></html>'
    '/page-c' = '<html><body><h1>C</h1><a href="/">home</a> <a href="/page-a">A</a></body></html>'
}

$listener = [System.Net.HttpListener]::new()
$listener.Prefixes.Add($prefix)
$listener.Start()
Write-Host "Local test site listening on $prefix"

try {
    while ($listener.IsListening) {
        $ctx = $listener.GetContext()
        $path = $ctx.Request.Url.AbsolutePath
        if ($pages.ContainsKey($path)) {
            $bytes = [System.Text.Encoding]::UTF8.GetBytes($pages[$path])
            $ctx.Response.ContentType = 'text/html; charset=utf-8'
            $ctx.Response.OutputStream.Write($bytes, 0, $bytes.Length)
        } else {
            $ctx.Response.StatusCode = 404
        }
        $ctx.Response.Close()
    }
} finally {
    $listener.Stop()
}
