httpServer = new HttpServer("http://" + ipAddress + ":3000"); 

//  ルートパスを登録(カレントディレクトリ内のpublic) 
httpServer.DocumentRootPath = "./public"; 

// onGet ハンドラーの登録 
httpServer.OnGet += HttpServer_OnGet
//  サービスroboCmd を/robo として登録する 
httpServer.AddWebSocketService<roboCmd>("/robo"); 

// httpServer を起動 
httpServer.Start();