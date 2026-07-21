#include "mbed.h"

#include <algorithm>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <string>
#include <vector>

using std::string;
using std::vector;

Serial pc(USBTX, USBRX);
DigitalOut statusLed(LED1);

enum CardType {
    LIGHT,
    TANE,
    TAN,
    KASU
};

struct CardInfo {
    int month;
    int num;
    CardType type;
    bool isRedTan;
    bool isBlueTan;
    bool isAnimal;
    bool isRain;
};

struct YakuResult {
    int score;
    vector<string> yakuList;
};

struct GameState {
    vector<string> deck;
    vector<string> field;
    vector<string> hand_p1;
    vector<string> hand_p2;
    vector<string> taken_p1;
    vector<string> taken_p2;
    string turn;
    bool koi_p1;
    bool koi_p2;

    GameState() : turn("p1"), koi_p1(false), koi_p2(false) {}
};

static GameState state;

static CardInfo get_card_info(const string &id) {
    CardInfo info;
    size_t pos = id.find("-");
    info.month = atoi(id.substr(0, pos).c_str());
    info.num = atoi(id.substr(pos + 1).c_str());

    if (id == "1-2" || id == "3-1" || id == "8-1" || id == "11-1" || id == "12-1") {
        info.type = LIGHT;
    } else if (id == "2-1" ||id == "4-1" || id == "5-1" || id == "6-1" || id == "7-1"||id == "8-2" || id == "9-1" || id == "10-1"||id == "11-3") {
        info.type = TANE;
    } else if (id == "1-1" ||id == "2-2" ||id == "3-2" ||id == "4-2" ||id == "5-2" ||id == "6-2" ||id == "7-2" ||id == "9-2" ||id == "10-2" ||id == "11-2") {
        info.type = TAN;
    } else {
        info.type = KASU;
    }

    info.isRedTan = (id == "1-1" || id == "2-2" || id == "3-2");
    info.isBlueTan = (id == "6-2" || id == "9-2" || id == "10-2");
    info.isAnimal = (id == "6-1" || id == "7-1" || id == "10-1");
    info.isRain = (id == "11-1");
    return info;
}

static YakuResult calc_yaku_detail(const vector<string> &taken) {
    YakuResult result;
    result.score = 0;

    int light = 0;
    int tane = 0;
    int tan = 0;
    int kasu = 0;
    int redTan = 0;
    int blueTan = 0;
    int animals = 0;
    bool hasRain = false;

    for (size_t i = 0; i < taken.size(); ++i) {
        CardInfo info = get_card_info(taken[i]);
        switch (info.type) {
            case LIGHT: light++; break;
            case TANE:  tane++; break;
            case TAN:   tan++; break;
            case KASU:  kasu++; break;
        }
        if (info.isRedTan) redTan++;
        if (info.isBlueTan) blueTan++;
        if (info.isAnimal) animals++;
        if (info.isRain) hasRain = true;
    }

    if (light == 5) {
        result.score += 10;
        result.yakuList.push_back("五光");
    } else if (light == 4 && !hasRain) {
        result.score += 8;
        result.yakuList.push_back("四光");
    } else if (light == 4 && hasRain) {
        result.score += 7;
        result.yakuList.push_back("雨四光");
    } else if (light == 3 && !hasRain) {
        result.score += 5;
        result.yakuList.push_back("三光");
    }

    if (animals == 3) {
        result.score += 5;
        result.yakuList.push_back("猪鹿蝶");
    }
    if (redTan == 3) {
        result.score += 5;
        result.yakuList.push_back("赤短");
    }
    if (blueTan == 3) {
        result.score += 5;
        result.yakuList.push_back("青短");
    }
    if (tane >= 10) {
        result.score += (tane - 9);
        result.yakuList.push_back("タネ");
    }
    if (tan >= 10) {
        result.score += (tan - 9);
        result.yakuList.push_back("短冊");
    }
    if (kasu >= 10) {
        result.score += (kasu - 9);
        result.yakuList.push_back("カス");
    }

    return result;
}

static int calc_score_player(const string &playerId) {
    const vector<string> &taken = (playerId == "p1") ? state.taken_p1 : state.taken_p2;
    YakuResult y = calc_yaku_detail(taken);
    bool koi = (playerId == "p1") ? state.koi_p1 : state.koi_p2;
    return koi ? (y.score * 2) : y.score;
}

static void init_deck() {
    state.deck.clear();
    for (int month = 1; month <= 12; ++month) {
        for (int num = 1; num <= 4; ++num) {
            char buf[8];
            sprintf(buf, "%d-%d", month, num);
            state.deck.push_back(string(buf));
        }
    }
}

static void shuffle_deck() {
    srand(time(NULL));
    for (int i = (int)state.deck.size() - 1; i > 0; --i) {
        int j = rand() % (i + 1);
        std::swap(state.deck[i], state.deck[j]);
    }
}

static string draw_card() {
    if (state.deck.empty()) {
        return string("");
    }
    string c = state.deck.back();
    state.deck.pop_back();
    return c;
}

static void start_game() {
    init_deck();
    shuffle_deck();

    state.field.clear();
    state.hand_p1.clear();
    state.hand_p2.clear();
    state.taken_p1.clear();
    state.taken_p2.clear();
    state.koi_p1 = false;
    state.koi_p2 = false;

    for (int i = 0; i < 8; ++i) {
        state.hand_p1.push_back(draw_card());
        state.hand_p2.push_back(draw_card());
    }

    for (int i = 0; i < 8; ++i) {
        state.field.push_back(draw_card());
    }

    state.turn = "p1";
}

static void append_string_array(string &json, const vector<string> &values) {
    json += "[";
    for (size_t i = 0; i < values.size(); ++i) {
        if (i > 0) {
            json += ",";
        }
        json += "\"";
        json += values[i];
        json += "\"";
    }
    json += "]";
}

static string build_state_json() {
    YakuResult y1 = calc_yaku_detail(state.taken_p1);
    YakuResult y2 = calc_yaku_detail(state.taken_p2);
    char buf[32];

    string json = "{";
    json += "\"type\":\"state\",";

    json += "\"field\":";
    append_string_array(json, state.field);
    json += ",";

    json += "\"hands\":{\"p1\":";
    append_string_array(json, state.hand_p1);
    json += ",\"p2\":";
    append_string_array(json, state.hand_p2);
    json += "},";

    json += "\"taken\":{\"p1\":";
    append_string_array(json, state.taken_p1);
    json += ",\"p2\":";
    append_string_array(json, state.taken_p2);
    json += "},";

    json += "\"yaku\":{\"p1\":";
    append_string_array(json, y1.yakuList);
    json += ",\"p2\":";
    append_string_array(json, y2.yakuList);
    json += "},";

    json += "\"score\":{";
    sprintf(buf, "%d", calc_score_player("p1"));
    json += "\"p1\":";
    json += buf;
    json += ",";
    sprintf(buf, "%d", calc_score_player("p2"));
    json += "\"p2\":";
    json += buf;
    json += "},";

    json += "\"turn\":\"";
    json += state.turn;
    json += "\"}";

    return json;
}

static void print_state() {
    string json = build_state_json();
    pc.printf("%s\r\n", json.c_str());
}

static void handle_koi(const string &playerId) {
    if (playerId == "p1") {
        state.koi_p1 = true;
    } else {
        state.koi_p2 = true;
    }
}

static void handle_agari(const string &playerId) {
    char buf[32];
    int score = calc_score_player(playerId);
    sprintf(buf, "%d", score);
    pc.printf("{\"type\":\"game_end\",\"winner\":\"%s\",\"score\":%s}\r\n", playerId.c_str(), buf);
}

static void handle_play(const string &playerId, const string &handCard, const string &fieldCard) {
    vector<string> *hand = (playerId == "p1") ? &state.hand_p1 : &state.hand_p2;
    vector<string> *taken = (playerId == "p1") ? &state.taken_p1 : &state.taken_p2;

    vector<string>::iterator it = std::find(hand->begin(), hand->end(), handCard);
    if (it == hand->end()) {
        return;
    }

    hand->erase(it);

    vector<string>::iterator fieldIt = std::find(state.field.begin(), state.field.end(), fieldCard);
    if (fieldIt != state.field.end()) {
        state.field.erase(fieldIt);
        taken->push_back(handCard);
        taken->push_back(fieldCard);
    } else {
        state.field.push_back(handCard);
    }

    YakuResult y = calc_yaku_detail(*taken);
    if (!y.yakuList.empty()) {
        pc.printf("{\"type\":\"koi_prompt\",\"player\":\"%s\"}\r\n", playerId.c_str());
    }

    state.turn = (playerId == "p1") ? "p2" : "p1";
}

static void handle_draw(const string &playerId) {
    string card = draw_card();
    if (card.empty()) {
        return;
    }

    if (playerId == "p1") {
        state.hand_p1.push_back(card);
    } else {
        state.hand_p2.push_back(card);
    }

    state.turn = (playerId == "p1") ? "p2" : "p1";
}

static string extract_json_string(const string &msg, const char *key) {
    string needle = string("\"") + key + "\":";
    size_t pos = msg.find(needle);
    if (pos == string::npos) {
        return string("");
    }

    pos += needle.size();
    if (pos >= msg.size() || msg[pos] != '"') {
        return string("");
    }

    ++pos;
    size_t end = msg.find('"', pos);
    if (end == string::npos) {
        return string("");
    }

    return msg.substr(pos, end - pos);
}

static string extract_json_action(const string &msg) {
    return extract_json_string(msg, "action");
}

static void process_message(const string &message) {
    if (message.empty()) {
        return;
    }

    if (message[0] == '{') {
        string action = extract_json_action(message);

        if (action == "start") {
            start_game();
            pc.printf("{\"type\":\"info\",\"message\":\"game started\"}\r\n");
            print_state();
            return;
        }

        if (action == "state") {
            print_state();
            return;
        }

        if (action == "play") {
            string handCard = extract_json_string(message, "handCard");
            string fieldCard = extract_json_string(message, "fieldCard");
            if (handCard.empty()) {
                handCard = extract_json_string(message, "card");
            }

            if (handCard.empty()) {
                pc.printf("{\"type\":\"error\",\"message\":\"handCard/card is missing\"}\r\n");
                return;
            }

            handle_play(state.turn, handCard, fieldCard);
            print_state();
            return;
        }

        if (action == "draw") {
            handle_draw(state.turn);
            print_state();
            return;
        }

        if (action == "koi-koi" || action == "koi") {
            handle_koi(state.turn);
            print_state();
            return;
        }

        if (action == "agari") {
            handle_agari(state.turn);
            return;
        }

        pc.printf("{\"type\":\"error\",\"message\":\"unknown json action\"}\r\n");
        return;
    }

    char cmd[16] = {0};
    char arg1[16] = {0};
    char arg2[16] = {0};
    int count = sscanf(message.c_str(), "%15s %15s %15s", cmd, arg1, arg2);

    if (count <= 0) {
        return;
    }

    if (strcmp(cmd, "start") == 0) {
        start_game();
        pc.printf("{\"type\":\"info\",\"message\":\"game started\"}\r\n");
        print_state();
        return;
    }

    if (strcmp(cmd, "state") == 0) {
        print_state();
        return;
    }

    if (strcmp(cmd, "play") == 0) {
        if (count < 3) {
            pc.printf("{\"type\":\"error\",\"message\":\"usage: play <handCard> <fieldCard>\"}\r\n");
            return;
        }
        handle_play(state.turn, string(arg1), string(arg2));
        print_state();
        return;
    }

    if (strcmp(cmd, "draw") == 0) {
        handle_draw(state.turn);
        print_state();
        return;
    }

    if (strcmp(cmd, "koi") == 0 || strcmp(cmd, "koi-koi") == 0) {
        handle_koi(state.turn);
        print_state();
        return;
    }

    if (strcmp(cmd, "agari") == 0) {
        handle_agari(state.turn);
        return;
    }

    pc.printf("{\"type\":\"error\",\"message\":\"unknown command\"}\r\n");
}

int main() {
    pc.baud(115200);
    statusLed = 1;
    pc.printf("hanahuda serial ready\r\n");

    start_game();
    print_state();

    char line[128];
    int length = 0;

    while (true) {
        while (pc.readable()) {
            char ch = pc.getc();
            if (ch == '\r' || ch == '\n') {
                if (length > 0) {
                    line[length] = '\0';
                    process_message(string(line));
                    length = 0;
                    statusLed = !statusLed;
                }
            } else if (length < (int)sizeof(line) - 1) {
                line[length++] = ch;
            }
        }

        wait_ms(10);
    }
}
