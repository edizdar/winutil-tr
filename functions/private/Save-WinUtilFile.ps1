function Save-WinUtilFile {
    <#
    .SYNOPSIS
        Downloads a file and reports transfer progress.

    .PARAMETER ProgressCallback
        Called with the percentage completed and the total size in bytes. The size is -1 when
        the server sends no Content-Length, in which case only the final 100% call is made.
    #>
    param(
        [Parameter(Mandatory)]
        [uri]$Uri,

        [Parameter(Mandatory)]
        [string]$DestinationPath,

        [Parameter(Mandatory)]
        [scriptblock]$ProgressCallback
    )

    $response = $null
    $responseStream = $null
    $outputStream = $null

    try {
        try {
            $curProto = [Net.ServicePointManager]::SecurityProtocol
            if ($curProto -ne [Net.SecurityProtocolType]::SystemDefault) {
                [Net.ServicePointManager]::SecurityProtocol = ($curProto -bor [Net.SecurityProtocolType]::Tls12)
            }
        } catch {}
        $request = [System.Net.WebRequest]::Create($Uri)
        if ($request -is [System.Net.HttpWebRequest]) {
            $request.UserAgent = "WinUtil-TR/2.4"
            $request.Timeout = 30000
            $request.ReadWriteTimeout = 30000
        }
        $response = $request.GetResponse()
        $totalBytes = $response.ContentLength
        $responseStream = $response.GetResponseStream()
        $outputStream = [System.IO.File]::Create($DestinationPath)
        $buffer = New-Object byte[] 81920
        $downloadedBytes = 0L
        $lastPercent = -1

        while (($bytesRead = $responseStream.Read($buffer, 0, $buffer.Length)) -gt 0) {
            $outputStream.Write($buffer, 0, $bytesRead)
            $downloadedBytes += $bytesRead

            if ($totalBytes -gt 0) {
                $percent = [Math]::Min(100, [int](($downloadedBytes / $totalBytes) * 100))
                if ($percent -ne $lastPercent) {
                    & $ProgressCallback $percent $totalBytes
                    $lastPercent = $percent
                }
            }
        }

        if ($lastPercent -ne 100) {
            & $ProgressCallback 100 $totalBytes
        }
    }
    finally {
        if ($null -ne $outputStream) {
            $outputStream.Dispose()
        }
        if ($null -ne $responseStream) {
            $responseStream.Dispose()
        }
        if ($null -ne $response) {
            $response.Dispose()
        }
    }
}
