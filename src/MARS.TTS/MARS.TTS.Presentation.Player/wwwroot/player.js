(function () {
    const connection = new signalR.HubConnectionBuilder()
        .withUrl("/hubs/tts")
        .withHubProtocol(new signalR.protocols.msgpack.MessagePackHubProtocol())
        .withAutomaticReconnect()
        .build();

    const audioContext = new (window.AudioContext || window.webkitAudioContext)();
    const gainNode = audioContext.createGain();
    gainNode.connect(audioContext.destination);
    gainNode.gain.value = 2.0;

    // Браузер создаёт AudioContext в состоянии "suspended" и не выпускает звук
    // до первого жеста пользователя: сообщения декодируются, но тишина.
    // Возобновляем контекст на первом жесте и перед каждой попыткой проиграть.
    function resumeAudioContext() {
        if (audioContext.state === "suspended") {
            audioContext.resume().catch((e) => console.error("audio resume failed", e));
        }
    }

    ["pointerdown", "keydown", "touchstart"].forEach((eventName) =>
        window.addEventListener(eventName, resumeAudioContext)
    );

    const queue = [];
    let playing = false;

    function enqueue(wavBytes, sampleRate) {
        queue.push({ wavBytes, sampleRate });
        if (!playing) playNext();
    }

    async function playNext() {
        if (queue.length === 0) { playing = false; return; }
        playing = true;
        const item = queue.shift();
        try {
            resumeAudioContext();
            const buffer = await audioContext.decodeAudioData(item.wavBytes.slice(0).buffer);
            const src = audioContext.createBufferSource();
            src.buffer = buffer;
            src.connect(gainNode);
            src.onended = () => { playing = false; playNext(); };
            src.start();
        } catch (e) {
            console.error("decode/play failed", e);
            playing = false;
            playNext();
        }
    }

    connection.on("TtsAudioReady", (id, messageId, wav, sampleRate, durationMs, user, text) => {
        const bytes = wav instanceof Uint8Array ? wav : new Uint8Array(wav);
        enqueue(bytes, sampleRate);
    });

    connection.on("TtsStateChanged", (isStopped, volume) => {
        const gain = Math.max(0, Math.min(4, (volume / 2.0) * 4.0));
        gainNode.gain.value = isStopped ? 0 : gain;
        if (isStopped) { queue.length = 0; }
    });

    connection.on("TtsStopped", () => { queue.length = 0; });

    connection.start().catch(err => console.error("signalr start failed", err));
})();
