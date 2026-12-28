using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using System.Collections;
using UnityEngine.UIElements;
namespace Flutwerk.Tests {
    public class RuntimeSmoke {
        [UnityTest]
        public IEnumerator CityAndHudLoad(){
            yield return null;
            var player=Object.FindAnyObjectByType<Player>();
            if(!player){player=new GameObject("Test").AddComponent<Player>();yield return null;}
            Assert.IsNotNull(player.City);
            Assert.Greater(player.City.People.Count,1000);
            Assert.IsNotNull(player.GetComponent<UIDocument>().rootVisualElement.Q("dock"));
            Assert.IsNotNull(Camera.main);
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
    }
}
