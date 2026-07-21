
let myId = "";
let joined = false;
let draggedCardId = "";

const wsUrl = `${location.protocol === "https:" ? "wss" : "ws"}://${location.host}/hanahuda`;
const ws = new WebSocket(wsUrl);

let gameState = {
  field: [],
  hand: [],
  taken: [[], []],
  scores: [0, 0],
  capturedCounts: [0, 0],
  playerNames: ["Player 1", "Player 2"],
  currentTurn: 0,
  currentTurnName: "",
  started: false,
  finished: false,
  statusMessage: "接続中です",
  lastAction: "",
  winnerText: ""
};

function $(id) {
  return document.getElementById(id);
}

function safeSetText(id, text) {
  const el = $(id);
  if (el) {
    el.textContent = text;
  }
}

function send(payload) {
  if (ws.readyState !== WebSocket.OPEN) {
    console.warn("WebSocket is not open yet");
    return;
  }
  ws.send(JSON.stringify(payload));
}

function sendJoin() {
  send({ type: "join", name: "player" });
}

function canPlayNow() {
  return joined && gameState.started && !gameState.finished && gameState.currentTurn === (myId === "p1" ? 0 : 1);
}

function sendPlay(handCardId, fieldCardId = null) {
  send({
    type: "play",
    handCardId: handCardId,
    fieldCardId: fieldCardId
  });
}

function handleHandDragStart(cardId, event) {
  if (!canPlayNow()) {
    event.preventDefault();
    return;
  }

  draggedCardId = cardId;
  event.dataTransfer.effectAllowed = "move";
  event.dataTransfer.setData("text/plain", cardId);
}

function handleFieldDrop(fieldCardId, event) {
  event.preventDefault();

  const handCardId = event.dataTransfer.getData("text/plain") || draggedCardId;
  if (!handCardId) {
    return;
  }

  sendPlay(handCardId, fieldCardId);
  draggedCardId = "";
}

function handleFieldAreaDrop(event) {
  event.preventDefault();

  const handCardId = event.dataTransfer.getData("text/plain") || draggedCardId;
  if (!handCardId) {
    return;
  }

  sendPlay(handCardId, null);
  draggedCardId = "";
}

function allowDrop(event) {
  event.preventDefault();
  if (event.dataTransfer) {
    event.dataTransfer.dropEffect = "move";
  }
}

function renderField() {
  const fieldEl = $("field");
  if (!fieldEl) {
    return;
  }

  fieldEl.innerHTML = "";
  fieldEl.ondragover = allowDrop;
  fieldEl.ondrop = handleFieldAreaDrop;

  gameState.field.forEach(card => {
    const img = document.createElement("img");
    img.src = `cards/${card.id}.jpg`;
    img.className = "card";
    img.alt = card.title || card.id;
    img.draggable = false;
    img.ondragover = allowDrop;
    img.ondrop = event => handleFieldDrop(card.cardId, event);
    fieldEl.appendChild(img);
  });
}

function renderHand() {
  const handEl = $("my-hand");
  if (!handEl) {
    return;
  }

  handEl.innerHTML = "";
  gameState.hand.forEach(card => {
    const img = document.createElement("img");
    img.src = `cards/${card.id}.jpg`;
    img.className = "card";
    img.alt = card.title || card.id;
    img.draggable = canPlayNow();
    img.addEventListener("dragstart", event => handleHandDragStart(card.cardId, event));
    handEl.appendChild(img);
  });
}

function renderCaptured() {
  const myTakenEl = $("my-taken");
  const oppTakenEl = $("opp-taken");
  const myIndex = myId === "p1" ? 0 : 1;
  const oppIndex = myId === "p1" ? 1 : 0;

  if (myTakenEl) {
    myTakenEl.innerHTML = "";
    const mine = gameState.taken[myIndex] || [];
    mine.forEach(card => {
      const img = document.createElement("img");
      img.src = `cards/${card.id}.jpg`;
      img.className = "card";
      img.alt = card.title || card.id;
      myTakenEl.appendChild(img);
    });
  }
  if (oppTakenEl) {
    oppTakenEl.innerHTML = "";
    const theirs = gameState.taken[oppIndex] || [];
    theirs.forEach(card => {
      const img = document.createElement("img");
      img.src = `cards/${card.id}.jpg`;
      img.className = "card";
      img.alt = card.title || card.id;
      oppTakenEl.appendChild(img);
    });
  }
}

function renderScores() {
  safeSetText("my-score", String(gameState.scores[myId === "p1" ? 0 : 1] || 0));
  safeSetText("opp-score", String(gameState.scores[myId === "p1" ? 1 : 0] || 0));
}

function renderYaku() {
  const myYakuEl = $("my-yaku");
  const oppYakuEl = $("opp-yaku");

  if (myYakuEl) {
    myYakuEl.innerHTML = "";
  }
  if (oppYakuEl) {
    oppYakuEl.innerHTML = "";
  }
}

function renderTurn() {
  const turnText = gameState.currentTurn === (myId === "p1" ? 0 : 1)
    ? "あなたのターン"
    : "相手のターン";
  safeSetText("turn-indicator", turnText);
}

function renderStatus() {
  const lines = [];
  if (gameState.statusMessage) {
    lines.push(gameState.statusMessage);
  }
  if (gameState.lastAction) {
    lines.push(gameState.lastAction);
  }
  if (gameState.finished && gameState.winnerText) {
    lines.push(gameState.winnerText);
  }
  safeSetText("result", lines.join(" / "));
}

function renderGame() {
  renderField();
  renderHand();
  renderCaptured();
  renderScores();
  renderYaku();
  renderTurn();
  renderStatus();
}

ws.onopen = () => {
  console.log("connected", wsUrl);
  sendJoin();
};

ws.onmessage = (event) => {
  const data = JSON.parse(event.data);

  if (data.type === "joinResult") {
    myId = data.playerIndex === 0 ? "p1" : "p2";
    joined = true;
    renderStatus();
    return;
  }

  if (data.type === "state") {
    gameState = data;
    if (typeof data.playerIndex === "number") {
      myId = data.playerIndex === 0 ? "p1" : "p2";
    }
    joined = true;
    renderGame();
  }
};

ws.onerror = () => {
  safeSetText("result", "WebSocket 接続に失敗しました");
};

const startBtn = $("start-btn");
if (startBtn) {
  startBtn.onclick = () => {
    if (!joined) {
      sendJoin();
      return;
    }
    send({ type: "restart" });
  };
}

const koiBtn = $("koi-btn");
if (koiBtn) {
  koiBtn.onclick = () => {
    send({ type: "koi-koi" });
  };
}

const agariBtn = $("agari-btn");
if (agariBtn) {
  agariBtn.onclick = () => {
    send({ type: "agari" });
  };
}

const restartBtn = $("restart-btn");
if (restartBtn) {
  restartBtn.onclick = () => {
    send({ type: "restart" });
  };
}
